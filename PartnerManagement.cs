using static Marketplace.Database;
using static Marketplace.Flow;
using static Marketplace.Html;

namespace Marketplace;

internal static class PartnerManagement
{
    private const string Path = "/partner/manage";

    public static void Map(WebApplication app)
    {
        var routes = app.MapGroup(Path).RequireAuthorization(p => p.RequireRole("Partner"));
        routes.MapGet("", Manage);
        routes.MapPost("", Save);
    }

    private static Task<List<Row>> Business(HttpContext c, Database db) => db.QueryAsync(
        "SELECT * FROM dbo.h_MyBusiness(@id)", c.RequestAborted, Int("@id", UserId(c)));

    private static string FieldInput(string label, string name, string type, string attributes = "") =>
        $"<label>{label}<input name='{name}' type='{type}' {attributes}></label>";

    private static async Task<IResult> Manage(HttpContext c, Html html, Database db)
    {
        if (!db.IsConfigured) return Unavailable(c, html);
        var business = (await Business(c, db)).SingleOrDefault();
        string Form(string action, string body, string button, string css = "") => html.Post(c, Path, Hidden("action", action) + body, button, css: css);
        var content = Heading("Manage business", business is null ? "Register your business to start selling." : "Your opening hours, products and discounts.") +
            Message(c, ("registered", "Business submitted for approval."), ("saved", "Changes saved."));
        if (business is null || business.Text("status") == "Rejected")
        {
            var zones = await db.QueryAsync("SELECT * FROM dbo.h_ZoneList ORDER BY zone_name", c.RequestAborted);
            if (business is not null) content += Notice("Your application was rejected. You can apply again.");
            content += Panel("Business application", Form("register",
                FieldInput("Name", "name", "text", "maxlength='100' required") +
                FieldInput("Description", "description", "text", "maxlength='255'") +
                FieldInput("Website", "website", "url", "maxlength='255'") +
                Select("Delivery zone", "zone", Options(zones, "zone_id", "zone_name")) +
                FieldInput("Opening hour", "opening", "time", "required") + FieldInput("Closing hour", "closing", "time", "required") +
                FieldInput("Expected delivery minutes", "minutes", "number", "required min='1'") + Phone("Phone (11 digits)") +
                Pick("Business type", "type", "Restaurant", "Pharmacy") +
                FieldInput("Cuisine type (restaurant)", "cuisine", "text", "maxlength='50' data-when='type=Restaurant'") +
                FieldInput("Food category (restaurant)", "food", "text", "maxlength='50' data-when='type=Restaurant'") +
                FieldInput("Pharmacy type (pharmacy)", "pharmacy", "text", "maxlength='50' data-when='type=Pharmacy'"), "Submit for approval"));
            return html.Page(c, "Manage business", content);
        }
        var phones = await db.QueryAsync("SELECT * FROM dbo.h_BusinessPhones(@id)", c.RequestAborted, Int("@id", business.Number("business_id")));
        content += Panel(business.Text("business_name"), $"<p>{Street.Chip(business.Text("status"))}</p>" +
            (business.Text("suspension_reason") is { Length: > 0 } reason ? Notice(reason) : "") +
            Form("profile", FieldInput("Opening hour", "opening", "time", Value(Format(business.GetValueOrDefault("opening_hour")))) +
                FieldInput("Closing hour", "closing", "time", Value(Format(business.GetValueOrDefault("closing_hour")))) +
                FieldInput("Website", "website", "url", "maxlength='255' " + Value(Street.Website(business.Text("link_website")))) + Phone("New phone (11 digits)"), "Update business") +
            "<p class='muted'>Each update adds one more phone number to your business.</p>") +
            Table("Business phones", phones, ("phone", "Phone"));
        var products = await db.QueryAsync("SELECT * FROM dbo.h_MyProducts(@id) ORDER BY product_name", c.RequestAborted, Int("@id", UserId(c)));
        content += Panel("Add a product", Form("product", ProductFields(null), "Add product")) + "<section class='catalog'><h2>Products</h2>" +
            (products.Count == 0 ? "<p class='muted'>No products yet. Add your first one above.</p>" : "");
        foreach (var product in products)
        {
            var id = Hidden("product", product.Text("product_id"));
            bool available = product.Flag("is_available");
            decimal discount = Number(product, "discount_amount");
            content += $"<details class='panel catalog-item'><summary>{Street.Goods(product.Text("product_name"), product.Text("category"))}<strong>{Encode(product.Text("product_name"))}</strong>" +
                $"<span>{EGP(Number(product, "final_price"))}{(discount > 0 ? $" <s>{EGP(Number(product, "price"))}</s>" : "")}</span>{Street.Chip(available ? "On sale" : "Hidden")}</summary>" +
                (Form("product", id + ProductFields(product), "Save product") +
                Form("availability", id + Hidden("available", available ? "0" : "1"), available ? "Stop selling it" : "Sell it again", "secondary") +
                Form("discount", id + FieldInput("Discount amount (EGP). Enter 0 to remove it.", "discount", "number",
                    $"min='0' max='{(Number(product, "price") / 2).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}' step='0.01' required " + Value(product.Text("discount_amount"))), "Save discount", "secondary")) + "</details>";
        }
        return html.Page(c, "Manage business", content + "</section>");
    }

    // Register_Business and Update_Business_Info both reject a call without a new phone number, so the forms ask for one up front.
    private static string Phone(string label) => FieldInput(label, "phone", "tel", "pattern='[0-9]{11}' maxlength='11' inputmode='numeric' required");

    private static string ProductFields(Row? row) =>
        FieldInput("Name", "name", "text", "maxlength='100' required " + Value(row?.Text("product_name"))) +
        FieldInput("Description", "description", "text", "maxlength='255' " + Value(row?.Text("description"))) +
        FieldInput("Category", "category", "text", "maxlength='50' required " + Value(row?.Text("category"))) +
        FieldInput("Price (EGP)", "price", "number", "min='0.01' step='0.01' required " + Value(row?.Text("price"))) +
        Hidden("available", row?.Flag("is_available") == false ? "0" : "1");

    private static async Task<IResult> Save(HttpContext c, Database db, Html html)
    {
        if (!db.IsConfigured) return Unavailable(c, html);
        var ct = c.RequestAborted;
        var f = await c.Request.ReadFormAsync(ct);
        var business = (await Business(c, db)).SingleOrDefault();
        if (f.Field("action") is "register" or "profile") return await SaveProfile(c, db, f, business);
        if (business is null) return Done(Path, -3, "saved", "profile");
        int? productId = null;
        Row? product = null;
        if (f.Field("product").Length > 0)
        {
            if (!Positive(f.Field("product"), out var id)) return Done(Path, -1, "saved", "product");
            productId = id;
            product = (await db.QueryAsync("SELECT * FROM dbo.h_MyProducts(@partner) WHERE product_id = @product", ct,
                Int("@partner", UserId(c)), Int("@product", id))).SingleOrDefault();
            if (product is null) return Done(Path, -3, "saved", "product");
        }
        int code;
        switch (f.Field("action"))
        {
            case "product" when f.Size("name", 100) && f.Size("description", 255, true) && f.Size("category", 50) &&
                Amount(f.Field("price"), out var price) && price > 0:
                code = await db.ExecuteAsync("dbo.Upsert_Product", ct, Int("@business_id", business.Number("business_id")), Id("@product_id", productId),
                    Text("@name", f.Field("name"), 100), Text("@description", f.Field("description"), 255), Text("@category", f.Field("category"), 50),
                    Money("@price", price), Flag("@is_available", product?.Flag("is_available") ?? true));
                break;
            case "availability" when productId.HasValue && f.Field("available") is "0" or "1":
                code = await db.ExecuteAsync("dbo.Toggle_Product_Status", ct, Id("@product_id", productId), Flag("@is_available", f.Field("available") == "1"));
                break;
            case "discount" when productId.HasValue && Amount(f.Field("discount"), out var discount):
                code = await db.ExecuteAsync("dbo.Set_Product_Promotion", ct, Id("@product_id", productId), Money("@discount_amount", discount));
                break;
            default: code = -1; break;
        }
        var about = f.Field("action") switch { "availability" => "availability-product", "discount" => "discount", _ => "product" };
        return Done(Path, code, "saved", about);
    }

    private static async Task<IResult> SaveProfile(HttpContext c, Database db, IFormCollection f, Row? business)
    {
        var ct = c.RequestAborted;
        var about = f.Field("action") == "profile" ? "profile" : "registered";
        var phone = f.Field("phone");
        var website = Street.Website(f.Field("website"));
        var opening = f.Field("opening");
        var closing = f.Field("closing");
        if (phone.Length != 0 && (phone.Length != 11 || !phone.All(char.IsAsciiDigit)) ||
            website.Length > 255 || (website.Length > 0 && (!Uri.TryCreate(website, UriKind.Absolute, out var url) || url.Scheme is not ("http" or "https"))))
            return Done(Path, -1, "saved", about);
        bool validOpen = TimeOnly.TryParseExact(opening, "HH:mm", out var open);
        bool validClose = TimeOnly.TryParseExact(closing, "HH:mm", out var close);
        if (opening.Length > 0 && !validOpen || closing.Length > 0 && !validClose) return Done(Path, -1, "saved", about);
        if (f.Field("action") == "profile")
        {
            if (business is null) return Done(Path, -3, "saved", "profile");
            return Done(Path, await db.ExecuteAsync("dbo.Update_Business_Info", ct, Int("@business_id", business.Number("business_id")),
                Time("@opening_hour", validOpen ? open : null), Time("@closing_hour", validClose ? close : null), Text("@phone", phone, 11, true), Text("@link_website", website, 255)), "saved", "profile");
        }
        string type = f.Field("type");
        if (!f.Size("name", 100) || !f.Size("description", 255, true) || !Positive(f.Field("zone"), out var zone) ||
            !Positive(f.Field("minutes"), out var minutes) || !validOpen || !validClose || type is not ("Restaurant" or "Pharmacy") ||
            (type == "Restaurant" && (!f.Size("cuisine", 50) || !f.Size("food", 50))) || (type == "Pharmacy" && !f.Size("pharmacy", 50)))
            return Done(Path, -1, "registered");
        return Done(Path, await db.ExecuteAsync("dbo.Register_Business", ct,
            Int("@partner_id", UserId(c)), Text("@name", f.Field("name"), 100), Text("@description", f.Field("description"), 255),
            Text("@link_website", website, 255), Int("@zone_id", zone), Time("@opening_hour", open), Time("@closing_hour", close),
            Int("@expected_delivery_time", minutes), Text("@phone", phone, 11, true), Text("@business_type", type, 20),
            Text("@cuisine_type", type == "Restaurant" ? f.Field("cuisine") : null, 50), Text("@food_category", type == "Restaurant" ? f.Field("food") : null, 50),
            Text("@pharmacy_type", type == "Pharmacy" ? f.Field("pharmacy") : null, 50)), "registered");
    }
}
