using System.Text;
using static Marketplace.Html;
using static Marketplace.Database;

namespace Marketplace;

public static class Workspaces
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/home", (HttpContext context) =>
            Results.Redirect("/" + Roles.Single(context.User.IsInRole).ToLowerInvariant())).RequireAuthorization();
        app.MapGet("/admin", Admin).RequireAuthorization(policy => policy.RequireRole("Admin"));
        app.MapPost("/admin/approval", Approval).RequireAuthorization(policy => policy.RequireRole("Admin"));
        app.MapGet("/partner", Partner).RequireAuthorization(policy => policy.RequireRole("Partner"));
        app.MapGet("/rider", Rider).RequireAuthorization(policy => policy.RequireRole("Rider"));
        app.MapPost("/rider/availability", Availability).RequireAuthorization(policy => policy.RequireRole("Rider"));
        app.MapPost("/rider/delivery", Delivery).RequireAuthorization(policy => policy.RequireRole("Rider"));
        app.MapGet("/customer", Customer).RequireAuthorization(policy => policy.RequireRole("Customer"));
        app.MapPost("/customer/address", Address).RequireAuthorization(policy => policy.RequireRole("Customer"));
    }

    private static IResult Setup(HttpContext context, Html html) => html.Page(context, "Connect the database",
        Heading("Database connection required", "Configure the SQL Server connection, then reopen the workspace."), 503);

    private static string Flash(HttpContext context, IReadOnlyDictionary<string, string> messages)
    {
        var key = context.Request.Query["result"].ToString();
        if (messages.TryGetValue(key, out var message)) return Notice(message, true);
        return int.TryParse(key, out var code) && code is >= -9 and < 0 ? Notice(Messages.For(context.Request.Query["about"].ToString(), code)) : "";
    }

    private static IResult Result(string route, int code, string success) => Flow.Done(route, code, success);

    private static async Task<IResult> Admin(HttpContext context, Html html, Database db)
    {
        if (!db.IsConfigured) return Setup(context, html);
        var ct = context.RequestAborted;
        var profile = (await db.QueryAsync("SELECT * FROM dbo.h_AdminProfile(@id)", ct, Int("@id", UserId(context)))).SingleOrDefault();
        if (profile is null) return Results.Redirect("/denied");
        var snapshot = (await db.QueryAsync("SELECT * FROM dbo.Platform_Health_Snapshot()", ct)).SingleOrDefault();
        var discrepancies = await db.QueryAsync("SELECT * FROM dbo.Reconcile_Order_Totals() ORDER BY order_id", ct);
        var pending = await db.QueryAsync("""
            SELECT * FROM dbo.PendingBusinessApprovals
            WHERE @is_super = 1 OR zone_name = @zone
            ORDER BY business_name;
            """, ct, Flag("@is_super", profile.Text("role") == "Super Admin"), Text("@zone", profile.Text("zone_name"), 50));
        var cards = string.Concat(pending.Select(b => $"<article class='panel'><h3>{Encode(b.Text("business_name"))}</h3>" +
            $"<p>{Encode(b.Text("business_type"))} in {Encode(b.Text("zone_name"))}, run by {Encode(b.Text("partner_name"))}</p><div class='actions'>" +
            html.Post(context, "/admin/approval", Hidden("business_id", b.Text("business_id")) + Hidden("action", "approve"), "Approve") +
            html.Post(context, "/admin/approval", Hidden("business_id", b.Text("business_id")) + Hidden("action", "reject"), "Reject", "Reject this application? The partner can apply again.", css: "danger") + "</div></article>"));
        var metrics = new (string Key, string Label)[] { ("active_businesses", "Active businesses"), ("available_riders", "Available riders"),
            ("orders_today", "Orders today"), ("avg_delivery_time_today", "Avg. delivery minutes"), ("low_ratings_today", "Low ratings today") };
        var content = Heading(profile.Text("admin_name"), profile.Text("role"), profile.Text("zone_name")) +
            Flash(context, new Dictionary<string, string> { ["approved"] = "Business approved.", ["rejected"] = "Business rejected." }) +
            "<section aria-labelledby='health'><h2 id='health'>Today</h2><div class='metric-grid'>" +
            string.Concat(metrics.Select(m => Metric(m.Label, Format(snapshot?.GetValueOrDefault(m.Key))))) + "</div></section>" +
            (discrepancies.Count == 0 ? Notice("All order totals reconcile.", true) : Notice("Some order totals do not match. Review the discrepancies below.") +
                Table("Order discrepancies", discrepancies, ("order_id", "Order"), ("expected_total", "Expected"), ("order_total", "Recorded"), ("payment_amount", "Paid"))) +
            "<section aria-labelledby='approvals'><h2 id='approvals'>Pending business approvals</h2>" +
            (cards.Length == 0 ? "<p class='muted'>There are no businesses waiting for your review.</p>" : $"<div class='cards'>{cards}</div>") + "</section>";
        return html.Page(context, "Admin workspace", content);
    }

    private static async Task<IResult> Approval(HttpContext context, Database db)
    {
        var form = await context.Request.ReadFormAsync(context.RequestAborted);
        var action = form["action"].ToString();
        if (action is not ("approve" or "reject") || !int.TryParse(form["business_id"], out int id) || id <= 0)
            return Result("/admin", -1, action == "reject" ? "rejected" : "approved");
        var code = await db.ExecuteAsync(action == "approve" ? "dbo.Approve_Business" : "dbo.Reject_Business", context.RequestAborted,
            Int("@business_id", id), Int("@admin_id", UserId(context)));
        return Result("/admin", code, action == "approve" ? "approved" : "rejected");
    }

    private static async Task<IResult> Partner(HttpContext context, Html html, Database db)
    {
        if (!db.IsConfigured) return Setup(context, html);
        var ct = context.RequestAborted;
        int id = UserId(context);
        var business = (await db.QueryAsync("SELECT * FROM dbo.h_MyBusiness(@id)", ct, Int("@id", id))).SingleOrDefault();
        var content = Heading("My business", "Review your business status and product catalog.");
        if (business is null)
            return html.Page(context, "Partner workspace", content + "<section class='panel'><h2>No business registered</h2><p>Register your business to start selling. An admin reviews it before it goes live.</p>" + Link("/partner/manage", "Register my business", "button") + "</section>");
        var products = await db.QueryAsync("SELECT * FROM dbo.h_MyProducts(@id)", ct, Int("@id", id));
        var phones = await db.QueryAsync("SELECT * FROM dbo.h_BusinessPhones(@id)", ct, Int("@id", business.Number("business_id")));
        bool live = business.Text("status") == "Active";
        content = "<div class='shop-top'>" + Street.Front(business.Number("business_id"), business.Text("business_name"), business.Text("business_type"),
                live, products.Where(p => p.Flag("is_available")), "h1") +
            $"<div class='shop-details'>{Street.Sign(business.Text("zone_name"))}<p>{Street.Chip(business.Text("status"))}</p><p>{Encode(business.Text("description"))}</p>" +
            $"<p>{Encode(Hours(business.GetValueOrDefault("opening_hour"), business.GetValueOrDefault("closing_hour")))}</p>" +
            (business.Text("suspension_reason").Length > 0 ? Notice(business.Text("suspension_reason")) : "") +
            $"<div class='actions'>{Link("/partner/manage", "Manage business", "button")}{Link("/partner/reports", "See sales", "text-link")}</div></div></div>" +
            Table("Product catalog", products, ("product_name", "Product"), ("category", "Category"), ("price", "Price (EGP)"),
                ("discount_amount", "Discount (EGP)"), ("is_available", "Available")) +
            Table("Business phones", phones, ("phone", "Phone"));
        return html.Page(context, "Partner workspace", content);
    }

    private static async Task<IResult> Rider(HttpContext context, Html html, Database db)
    {
        if (!db.IsConfigured) return Setup(context, html);
        var ct = context.RequestAborted;
        var profile = (await db.QueryAsync("SELECT * FROM dbo.h_RiderProfile(@id)", ct, Int("@id", UserId(context)))).SingleOrDefault();
        if (profile is null) return Results.Redirect("/denied");
        var deliveries = await db.QueryAsync("SELECT * FROM dbo.My_Active_Deliveries(@id) ORDER BY assigned_at, delivery_id", ct, Int("@id", UserId(context)));
        bool available = profile.Flag("is_available");
        var content = Heading(profile.Text("rider_name"), $"{profile.Text("vehicle_type")}, {profile.Text("plate_no")}", profile.Text("zone_name")) +
            Flash(context, new Dictionary<string, string> { ["availability"] = "Availability updated.", ["delivery"] = "Delivery status updated." }) +
            $"<section class='panel duty' data-on='{(available ? "yes" : "no")}'><div><h2>{(available ? "You’re available" : "You’re off duty")}</h2><p>{(available ? "New deliveries in your zone can be assigned to you." : "You won’t get new deliveries until you go available.")}</p></div>" +
            html.Post(context, "/rider/availability", Hidden("available", available ? "0" : "1"), available ? "Go unavailable" : "Go available", css: available ? "secondary" : "") + "</section>" +
            "<section aria-labelledby='deliveries'><h2 id='deliveries'>Active deliveries</h2>";
        if (deliveries.Count == 0) content += "<p class='muted'>You have no active deliveries.</p>";
        else
        {
            content += "<div class='cards wide'>" + string.Concat(deliveries.Select(d =>
            {
                bool pickedUp = d.Text("status") == "Picked Up";
                return $"<article class='panel'><h3>{Encode(d.Text("business_name"))}</h3><p class='muted'>Order {d.Number("order_id")}</p>" +
                    Street.Road(d.Text("status"), null, d.GetValueOrDefault("assigned_at"), null, null) +
                    $"<p>{(pickedUp ? "Deliver to" : "Pick up from the shop, then deliver to")} <strong>{Encode(d.Text("customer_name"))}</strong><br>{Encode(d.Text("address_description"))}</p>" +
                    html.Post(context, "/rider/delivery", Hidden("delivery_id", d.Text("delivery_id")) + Hidden("action", pickedUp ? "deliver" : "pickup"),
                        pickedUp ? "Mark delivered" : "Mark picked up") + "</article>";
            })) + "</div>";
        }
        return html.Page(context, "Rider workspace", content + "</section>");
    }

    private static async Task<IResult> Availability(HttpContext context, Database db)
    {
        var form = await context.Request.ReadFormAsync(context.RequestAborted);
        var value = form["available"].ToString();
        if (value is not ("0" or "1")) return Result("/rider", -1, "availability");
        var code = await db.ExecuteAsync("dbo.Set_Rider_Availability", context.RequestAborted, Int("@rider_id", UserId(context)), Flag("@is_available", value == "1"));
        return Result("/rider", code, "availability");
    }

    private static async Task<IResult> Delivery(HttpContext context, Database db)
    {
        var ct = context.RequestAborted;
        var form = await context.Request.ReadFormAsync(ct);
        var action = form["action"].ToString();
        if (action is not ("pickup" or "deliver") || !int.TryParse(form["delivery_id"], out int id) || id <= 0)
            return Result("/rider", -1, "delivery");
        var owned = await db.QueryAsync("SELECT delivery_id FROM dbo.My_Active_Deliveries(@rider) WHERE delivery_id = @delivery",
            ct, Int("@rider", UserId(context)), Int("@delivery", id));
        if (owned.Count == 0) return Result("/rider", -3, "delivery");
        var code = await db.ExecuteAsync(action == "pickup" ? "dbo.Mark_Picked_Up" : "dbo.Mark_Delivered", ct, Int("@delivery_id", id));
        return Result("/rider", code, "delivery");
    }

    private static async Task<IResult> Customer(HttpContext context, Html html, Database db)
    {
        if (!db.IsConfigured) return Setup(context, html);
        var ct = context.RequestAborted;
        int id = UserId(context);
        var profile = (await db.QueryAsync("SELECT * FROM dbo.h_CustomerProfile(@id)", ct, Int("@id", id))).SingleOrDefault();
        if (profile is null || profile.Text("account_status") != "Active") return Results.Redirect("/denied");
        var addresses = await db.QueryAsync("SELECT * FROM dbo.h_MyAddresses(@id) ORDER BY is_active DESC, description", ct, Int("@id", id));
        var zones = await db.QueryAsync("SELECT zone_id, zone_name FROM dbo.h_ZoneList ORDER BY zone_name", ct);
        var orders = await db.QueryAsync("SELECT * FROM dbo.My_Order_History(@id) ORDER BY order_date DESC, order_id DESC", ct, Int("@id", id));
        var addressList = new StringBuilder();
        foreach (var address in addresses)
        {
            var addressId = Hidden("address_id", address.Text("address_id"));
            addressList.Append($"<div class='record'><div><strong>{Encode(address.Text("description"))}</strong><p>{Encode(address.Text("zone_name"))}</p></div><div class='actions'>");
            if (address.Flag("is_active")) addressList.Append("<span class='chip' data-status='active'>Delivering here</span>");
            else addressList.Append(html.Post(context, "/customer/address", Hidden("action", "activate") + addressId, "Deliver here", css: "secondary"));
            addressList.Append(html.Post(context, "/customer/address", Hidden("action", "delete") + addressId, "Delete",
                "Delete this address? This cannot be undone. If it is your active address, another saved address becomes active.", css: "quiet"));
            addressList.Append("</div></div>");
        }
        var content = Heading(profile.Text("customer_name"), "", profile.Text("active_zone")) +
            Flash(context, new Dictionary<string, string> { ["added"] = "Address added and made active.", ["deleted"] = "Address deleted.", ["active"] = "Active address changed." }) +
            "<div class='metric-grid'>" + Metric("Wallet balance", Format(profile.GetValueOrDefault("wallet_balance")) + " EGP") +
            Metric("Active address", profile.Text("active_address") is { Length: > 0 } label ? label : "Add an address") + "</div>" +
            $"<div class='actions'>{Link("/shop", "Browse businesses", "button")}{Link("/shop/cards", "Saved cards")}</div>" +
            Flow.Panel("My orders", orders.Count == 0 ? "<p class='muted'>No orders yet. Your first one will show up here.</p>" : Flow.OrderList(orders.Take(5)) + (orders.Count > 5 ? Link("/shop/orders", "See all orders", "text-link") : "")) +
            "<section class='panel'><h2>Saved addresses</h2>" + (addresses.Count == 0 ? "<p>No addresses saved yet.</p>" : addressList.ToString()) +
            html.Post(context, "/customer/address", Hidden("action", "add") + Input("New address", "description", 150) +
                Select("Zone", "zone_id", zones.Select(z => (z.Text("zone_id"), z.Text("zone_name")))), "Add address") + (addresses.Count == 0 ? "" : Link("/shop/addresses", "Edit saved addresses", "text-link")) + "</section>";
        return html.Page(context, "Customer workspace", content);
    }

    private static async Task<IResult> Address(HttpContext context, Database db)
    {
        int user = UserId(context);
        var ct = context.RequestAborted;
        var form = await context.Request.ReadFormAsync(ct);
        var profile = await db.QueryAsync("SELECT customer_id FROM dbo.h_CustomerProfile(@id) WHERE account_status='Active'", ct, Int("@id", user));
        if (profile.Count == 0) return Results.Redirect("/denied");
        var action = form["action"].ToString();
        int code;
        if (action == "add")
        {
            var description = form["description"].ToString().Trim();
            if (description.Length is < 1 or > 150 || !int.TryParse(form["zone_id"], out int zone) || zone <= 0)
                return Result("/customer", -1, "added");
            code = await db.ExecuteAsync("dbo.Add_Customer_Address", ct, Int("@customer_id", user), Text("@description", description, 150), Int("@zone_id", zone));
            return Result("/customer", code, "added");
        }
        if (!int.TryParse(form["address_id"], out int address) || address <= 0) return Result("/customer", -1, action == "delete" ? "deleted" : "active");
        if (action == "activate")
        {
            code = await db.ExecuteAsync("dbo.Change_Active_Address", ct, Int("@customer_id", user), Int("@new_address_id", address));
            return Result("/customer", code, "active");
        }
        if (action == "delete")
        {
            code = await db.ExecuteAsync("dbo.Update_Delete_Customer_Address", ct, Int("@customer_id", user), Int("@address_id", address),
                Text("@description", null, 150), new Microsoft.Data.SqlClient.SqlParameter("@zone_id", System.Data.SqlDbType.Int) { Value = DBNull.Value },
                Text("@action", "Delete", 20));
            return Result("/customer", code, "deleted");
        }
        return Result("/customer", -1, "added");
    }

    internal static string Metric(string label, string value) =>
        $"<div class='metric'><span>{Encode(label)}</span><strong>{Encode(value)}</strong></div>";
}
