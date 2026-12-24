using System.Globalization;
using static Marketplace.Database;
using static Marketplace.Flow;
using static Marketplace.Html;

namespace Marketplace;

internal static class CustomerOrders
{
    public static void Map(RouteGroupBuilder routes)
    {
        routes.MapGet("/orders", History);
        routes.MapGet("/orders/{id:int}", Detail);
        routes.MapPost("/orders/{id:int}", Act);
        routes.MapGet("/addresses", Addresses);
        routes.MapPost("/addresses", EditAddress);
    }

    private static Task<List<Row>> Orders(HttpContext ctx, Database db) => db.QueryAsync(
        "SELECT * FROM dbo.My_Order_History(@customer) ORDER BY order_date DESC, order_id DESC", ctx.RequestAborted, Int("@customer", UserId(ctx)));

    private static async Task<IResult> History(HttpContext ctx, Html html, Database db)
    {
        var orders = await Orders(ctx, db);
        var content = Heading("My orders", "Open an order to see the status of each delivery.") + Message(ctx, ("placed", "Order placed."));
        if (orders.Count == 0) return html.Page(ctx, "My orders", content + Panel("No orders yet", Link("/shop", "Browse businesses", "button")));
        return html.Page(ctx, "My orders", content + OrderList(orders));
    }

    private static Task<List<Row>> Parts(HttpContext ctx, Database db, int id) => db.QueryAsync(
        "SELECT * FROM dbo.h_OrderSubOrders(@id) ORDER BY suborder_id", ctx.RequestAborted, Int("@id", id));

    private static async Task<IResult> Detail(HttpContext ctx, Html html, Database db, int id)
    {
        var order = (await Orders(ctx, db)).SingleOrDefault(row => row.Number("order_id") == id);
        if (order is null) return Results.NotFound();
        var ct = ctx.RequestAborted;
        var parts = await Parts(ctx, db, id);
        var performance = (await db.QueryAsync("SELECT * FROM dbo.ZoneDeliveryPerformance WHERE zone_name=@zone", ct,
            Text("@zone", order.Text("zone_name"), 50))).SingleOrDefault();
        var zoneMinutes = Convert.ToDouble(performance?.GetValueOrDefault("avg_tracking_time") ?? 0d, CultureInfo.InvariantCulture);
        // Order times are written with SQL Server's GETDATE(), so "now" must come from the same clock (the web server may be in another time zone).
        var now = (DateTime)(await db.QueryAsync("SELECT GETDATE() AS now", ct)).Single()["now"]!;
        var content = Heading($"Order {id}", $"Placed {Format(order.GetValueOrDefault("order_date"))}", order.Text("zone_name")) +
            Message(ctx, ("cancelled", "Order cancelled. The refund was recorded."), ("feedback", "Feedback submitted. Thank you."), ("rated", "Rider rating submitted. Thank you.")) +
            "<div class='split'><div>";
        var aside = Street.Receipt($"<h2>Receipt {Street.Chip(order.Text("status"))}</h2><dl>" +
            string.Concat(parts.Select(p => Street.Line(p.Text("business_name"), EGP(Number(p, "total_price"))) + Street.Line("Delivery", EGP(Number(p, "delivery_fee")), "sub"))) +
            (Number(order, "discount_amount") > 0 ? Street.Line("Voucher", "−" + EGP(Number(order, "discount_amount"))) : "") +
            Street.Line("Total", EGP(Number(order, "total_amount")), "total") + Street.Line("Paid by", order.Text("payment_method")) +
            (Number(order, "refunded_amount") > 0 ? Street.Line("Refunded", EGP(Number(order, "refunded_amount"))) : "") + "</dl>");
        foreach (var part in parts)
        {
            string status = part.Text("status");
            string body = Street.Road(status, order.GetValueOrDefault("order_date"), part.GetValueOrDefault("assigned_at"), part.GetValueOrDefault("picked_up_at"), part.GetValueOrDefault("delivered_at")) +
                (status == "Cancelled" ? $"<p>{Street.Chip(status)}</p>" : "") +
                (part.GetValueOrDefault("rider_name") is null ? "" : $"<p>Your rider is <strong>{Encode(part.Text("rider_name"))}</strong>.</p>");
            body += Estimate(status, order, part, zoneMinutes, now);
            if (status == "Delivered")
            {
                string suborder = Hidden("suborder_id", part.Number("suborder_id"));
                if (!part.Flag("has_feedback")) body += html.Post(ctx, $"/shop/orders/{id}", Hidden("action", "feedback") + suborder +
                    Input("Headline", "headline", 100) + Input("Feedback", "description", 500, required: false) + Pick("Business rating", "rating", "1", "2", "3", "4", "5"), "Leave feedback");
                if (part.GetValueOrDefault("delivery_id") is not null && part.GetValueOrDefault("rider_rating") is null)
                    body += html.Post(ctx, $"/shop/orders/{id}", Hidden("action", "rate") + suborder + Pick("Rider rating", "rating", "1", "2", "3", "4", "5"), "Rate rider");
            }
            content += Panel(part.Text("business_name"), body);
        }
        if (order.Text("status") is not ("Cancelled" or "Delivered") && parts.Count > 0 && parts.All(p => p.Text("status") is not ("Picked Up" or "Delivered")))
        {
            // Cancel_Order refunds everything that was paid and not yet refunded (helper_Refund); the payment amount equals the order total.
            var refund = EGP(Math.Max(Number(order, "total_amount") - Number(order, "refunded_amount"), 0));
            var destination = order.Text("payment_method") == "Cash" ? "It is recorded against your cash payment, so nothing is added to your wallet." : "It will be added to your wallet balance.";
            aside += Panel("Cancel order", $"<p>If you cancel, you get back <strong>{refund}</strong>. {destination}</p>" +
                html.Post(ctx, $"/shop/orders/{id}", Hidden("action", "cancel"), "Cancel order", $"Cancel order {id}? This cannot be undone. {refund} will be refunded. {destination}", css: "danger"));
        }
        var addresses = await db.QueryAsync("SELECT * FROM dbo.h_MyAddresses(@id) WHERE zone_name=@zone ORDER BY description", ct,
            Int("@id", UserId(ctx)), Text("@zone", order.Text("zone_name"), 50));
        if (addresses.Count > 0) aside += Panel("Order this again", html.Post(ctx, $"/shop/orders/{id}", Hidden("action", "reorder") +
            Select("Delivery address", "address_id", Options(addresses, "address_id", "description")), "Copy to cart",
            "Copy available items into a new cart and make the selected address active?", css: "secondary"));
        return html.Page(ctx, $"Order {id}", content + $"</div><aside>{aside}</aside></div>" + Link("/shop/orders", "Back to orders"));
    }

    // Predicts when a part of an order arrives from data the database already has:
    // the business's promised delivery time and the zone's real pickup-to-door average (ZoneDeliveryPerformance).
    // A zone average far above the promise (for example one very late delivery) is ignored so one outlier cannot push the estimate days ahead.
    private static string Estimate(string status, Row order, Row part, double zoneMinutes, DateTime now)
    {
        if (status is not ("Placed" or "Assigned" or "Picked Up")) return "";
        int promise = Math.Max(1, part.Number("expected_delivery_time"));
        bool zoneUsable = zoneMinutes > 0 && zoneMinutes <= promise * 3;
        DateTime arrival;
        string basis;
        if (status == "Picked Up" && part.GetValueOrDefault("picked_up_at") is DateTime pickup)
        {
            double ride = zoneUsable ? zoneMinutes : promise;
            arrival = pickup.AddMinutes(ride);
            basis = zoneUsable ? $"Picked up at {pickup:HH:mm}; deliveries in this zone take {zoneMinutes:0} min on average from pickup." :
                $"Picked up at {pickup:HH:mm}; based on the business's {promise}-minute delivery time.";
        }
        else if (order.GetValueOrDefault("order_date") is DateTime placed)
        {
            double minutes = zoneUsable ? Math.Max(promise, zoneMinutes) : promise;
            arrival = placed.AddMinutes(minutes);
            basis = zoneUsable ? $"The business promises {promise} min and this zone's real average is {zoneMinutes:0} min, so we use the longer one." :
                $"Based on the business's {promise}-minute delivery time.";
        }
        else return "";
        var left = (int)Math.Round((arrival - now).TotalMinutes);
        // "Any minute" stops being true after a few hours, so say plainly that the delivery is overdue.
        if (left < -180) return $"<p class='eta late'><strong>Overdue since {arrival.ToString("dd MMM, HH:mm", CultureInfo.InvariantCulture)}</strong><small>The rider has not marked this delivery as finished.</small></p>";
        string when = left > 0 ? $"In about {left} min" : "Running late, it should arrive any minute";
        return $"<p class='eta{(left > 0 ? "" : " late")}'><strong>Estimated arrival {arrival.ToString("dd MMM, HH:mm", CultureInfo.InvariantCulture)}</strong><span>{Encode(when)}</span><small>{Encode(basis)}</small></p>";
    }

    private static async Task<IResult> Act(HttpContext ctx, Database db, int id)
    {
        if (!(await Orders(ctx, db)).Any(order => order.Number("order_id") == id)) return Results.NotFound();
        string path = $"/shop/orders/{id}";
        var ct = ctx.RequestAborted;
        var form = await ctx.Request.ReadFormAsync(ct);
        string action = form.Field("action");
        if (action == "cancel") return Done(path, await db.ExecuteAsync("dbo.Cancel_Order", ct, Int("@order_id", id)), "cancelled");
        if (action == "reorder")
        {
            if (!Positive(form.Field("address_id"), out int address)) return Done(path, -1, "reorder");
            var code = await db.ExecuteAsync("dbo.Reorder", ct, Int("@order_id", id), Int("@address_id", address));
            return code == 0 ? Done("/shop/cart", 0, "reordered") : Done(path, code, "reorder");
        }
        if (action is not ("feedback" or "rate") || !Positive(form.Field("suborder_id"), out int part) ||
            !Positive(form.Field("rating"), out int rating) || rating > 5) return Done(path, -1, action == "rate" ? "rated" : "feedback");
        if (!(await Parts(ctx, db, id)).Any(row => row.Number("suborder_id") == part)) return Results.NotFound();
        if (action == "rate") return Done(path, await db.ExecuteAsync("dbo.Rate_Rider", ct, Int("@suborder_id", part), Int("@rider_rating", rating)), "rated");
        if (!form.Size("headline", 100) || !form.Size("description", 500, true)) return Done(path, -1, "feedback");
        return Done(path, await db.ExecuteAsync("dbo.Submit_Feedback", ct, Int("@suborder_id", part),
            Text("@headline", form.Field("headline"), 100), Text("@description", form.Field("description"), 500), Int("@rating", rating)), "feedback");
    }

    private static async Task<IResult> Addresses(HttpContext ctx, Html html, Database db)
    {
        var ct = ctx.RequestAborted;
        var addresses = await db.QueryAsync("SELECT * FROM dbo.h_MyAddresses(@id) ORDER BY description", ct, Int("@id", UserId(ctx)));
        var zones = await db.QueryAsync("SELECT * FROM dbo.h_ZoneList ORDER BY zone_name", ct);
        string content = Heading("Edit addresses", "Update the description or zone of a saved address.") + Message(ctx, ("saved", "Address updated."));
        if (addresses.Count == 0) content += "<p class='muted'>You have no saved addresses yet.</p>";
        foreach (var address in addresses)
            content += Panel(address.Text("description"), html.Post(ctx, "/shop/addresses", Hidden("address_id", address.Number("address_id")) +
                Input("Description", "description", 150, extra: Value(address.Text("description"))) +
                Select("Zone", "zone_id", Options(zones, "zone_id", "zone_name"), address.Text("zone_id")), "Save changes"));
        return html.Page(ctx, "Edit addresses", content + Link("/customer", "Add, activate or delete an address"));
    }

    private static async Task<IResult> EditAddress(HttpContext ctx, Database db)
    {
        var ct = ctx.RequestAborted;
        var form = await ctx.Request.ReadFormAsync(ct);
        if (!Positive(form.Field("address_id"), out int address) || !Positive(form.Field("zone_id"), out int zone) || !form.Size("description", 150))
            return Done("/shop/addresses", -1, "saved", "address-saved");
        return Done("/shop/addresses", await db.ExecuteAsync("dbo.Update_Delete_Customer_Address", ct, Int("@customer_id", UserId(ctx)), Int("@address_id", address),
            Text("@description", form.Field("description"), 150), Int("@zone_id", zone), Text("@action", "Update", 20)), "saved", "address-saved");
    }
}
