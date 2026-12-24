using static Marketplace.Database;
using static Marketplace.Flow;
using static Marketplace.Html;

namespace Marketplace;

internal static class AdminManagement
{
    private const string Path = "/admin/manage";

    public static void Map(WebApplication app)
    {
        var routes = app.MapGroup(Path).RequireAuthorization(p => p.RequireRole("Admin"));
        routes.MapGet("", Manage);
        routes.MapPost("", Save);
    }

    private static async Task<Row?> Profile(HttpContext c, Database db) => (await db.QueryAsync(
        "SELECT * FROM dbo.h_AdminProfile(@id)", c.RequestAborted, Int("@id", UserId(c)))).SingleOrDefault();

    private static async Task<IResult> Manage(HttpContext c, Database db, Html html)
    {
        if (!db.IsConfigured) return Unavailable(c, html);
        var profile = await Profile(c, db);
        if (profile is null) return Results.Redirect("/denied");
        var ct = c.RequestAborted;
        bool super = profile.Text("role") == "Super Admin";
        var status = c.Request.Query["status"].ToString();
        var type = c.Request.Query["type"].ToString();
        if (status == "All") status = "";
        if (type == "All") type = "";
        if (status is not ("" or "Pending" or "Active" or "Suspended" or "Rejected") || type is not ("" or "Restaurant" or "Pharmacy"))
            return html.Page(c, "Invalid filters", Notice("Choose a status and type from the available filters.") + Link(Path, "Reset filters"), 400);
        var businesses = await db.QueryAsync("SELECT * FROM dbo.allBusinessProfiles WHERE (@status IS NULL OR status = @status) AND (@type IS NULL OR business_type = @type) ORDER BY business_name",
            ct, Text("@status", status, 20), Text("@type", type, 20));
        var active = await db.QueryAsync("SELECT * FROM dbo.allBusinessProfiles WHERE status = 'Active' AND (@super = 1 OR zone_name = @zone) ORDER BY business_name",
            ct, Flag("@super", super), Text("@zone", profile.Text("zone_name"), 50));
        var customers = await db.QueryAsync("SELECT * FROM dbo.h_CustomerList WHERE account_status = 'Active' ORDER BY customer_name, username", ct);
        var vouchers = await db.QueryAsync("SELECT v.*, c.customer_name, CASE WHEN v.is_percentage = 1 THEN '%' ELSE 'EGP' END AS unit FROM dbo.ActiveVouchers v JOIN dbo.h_CustomerList c ON c.customer_id = v.customer_id ORDER BY v.expiry_date", ct);
        var lists = await db.QueryAsync("SELECT * FROM dbo.h_BlacklistedCustomers WHERE admin_id = @id ORDER BY customer_name", ct, Int("@id", UserId(c)));
        var zones = await db.QueryAsync("SELECT * FROM dbo.h_ZoneList ORDER BY zone_name", ct);
        var zoneOptions = Options(zones, "zone_id", "zone_name");
        var customerOptions = customers.Select(r => (r.Text("customer_id"), $"{r.Text("customer_name")} ({r.Text("username")})"));
        string Form(string action, string fields, string label, string? confirm = null, string css = "") => html.Post(c, Path, Hidden("action", action) + fields, label, confirm, css);
        string Filter(string label, string key, string selected, params string[] values) =>
            Select(label, key, new[] { ("All", "All") }.Concat(values.Select(v => (v, v))), selected.Length == 0 ? "All" : selected);
        var content = Heading("Manage the marketplace", profile.Text("role"), profile.Text("zone_name")) +
            Message(c, ("suspend", "Business suspended."), ("reinstate", "Business reinstated."), ("issue", "Voucher issued."),
                ("blacklist", "Customer blacklisted."), ("lift", "Blacklist lifted."), ("zone", "Zone created."), ("fee", "Delivery fee updated."),
                ("create-admin", "Admin account created."), ("assign", "Zone Admin assigned.")) +
            (super ? JumpLinks("Business profiles", "Suspend a business", "Suspended businesses", "Issue a voucher", "Blacklist a customer", "Delivery zones", "Create an admin")
                   : JumpLinks("Business profiles", "Suspend a business", "Issue a voucher", "Blacklist a customer", "Delivery zones")) +
            "<form method='get' class='panel filter'>" + Filter("Status", "status", status, "Pending", "Active", "Suspended", "Rejected") +
            Filter("Type", "type", type, "Restaurant", "Pharmacy") + "<button type='submit'>Filter businesses</button></form>" +
            Table("Business profiles", businesses, ("business_name", "Business"), ("business_type", "Type"), ("zone_name", "Zone"),
                ("partner_name", "Partner"), ("status", "Status"), ("opening_hour", "Opening"), ("closing_hour", "Closing")) +
            Panel("Suspend a business", active.Count == 0 ? Notice("There are no active businesses you can suspend.") : Form("suspend",
                Select("Business", "business", active.Select(r => (r.Text("business_id"), $"{r.Text("business_name")}, {r.Text("zone_name")}"))) +
                Input("Reason", "reason", 255), "Suspend business", "Suspend this business? It will stop taking orders and pending order parts may be cancelled.", "danger")) +
            Panel("Issue a voucher", Form("issue", Select("Customer", "customer", customerOptions) + Input("Promo code", "promo", 30) +
                Pick("Discount type", "discount_type", "Fixed amount", "Percentage") + AmountInput("Discount amount") + Input("Expiry date", "expiry", type: "date", extra: $"min='{DateTime.Today:yyyy-MM-dd}'"), "Issue voucher")) +
            Table("Active vouchers", vouchers, ("promo_code", "Code"), ("customer_name", "Customer"), ("amount", "Amount"), ("unit", "Unit"), ("expiry_date", "Expiry")) +
            Panel("Blacklist a customer", Form("blacklist", Select("Customer", "customer", customerOptions) + Input("Reason", "reason", 255),
                "Blacklist customer", "Blacklist this customer? They will lose access and pending orders may be cancelled.", "danger")) +
            Table("Blacklists you set", lists, ("customer_name", "Customer"), ("reason", "Reason")) +
            (lists.Count == 0 ? "" : Panel("Lift a blacklist", Form("lift", Select("Customer", "customer", Options(lists, "customer_id", "customer_name")), "Lift blacklist"))) +
            Table("Delivery zones", zones, ("zone_name", "Zone"), ("delivery_fee", "Delivery fee (EGP)"));
        if (super)
        {
            var suspended = await db.QueryAsync("SELECT * FROM dbo.h_SuspendedBusinesses ORDER BY business_name", ct);
            var admins = await db.QueryAsync("SELECT * FROM dbo.h_AdminList WHERE role = 'Zone Admin' ORDER BY admin_name, username", ct);
            content += Table("Suspended businesses", suspended, ("business_name", "Business"), ("zone_name", "Zone"), ("suspension_reason", "Reason")) +
                (suspended.Count == 0 ? "" : Panel("Reinstate a business", Form("reinstate", Select("Business", "business", Options(suspended, "business_id", "business_name")), "Reinstate business"))) +
                Panel("Create a zone", Form("zone", Input("Zone name", "name", 50) + AmountInput("Delivery fee (EGP)"), "Create zone")) +
                Panel("Change a zone fee", Form("fee", Select("Zone", "zone", zoneOptions) + AmountInput("New fee (EGP)"), "Update fee")) +
                Panel("Create an admin", Form("create-admin", Input("First name", "first", 30) + Input("Middle name", "middle", 30, required: false) +
                    Input("Last name", "last", 30) + Input("Username", "username", 30) + Input("Password", "password", 30, "password", extra: "autocomplete='new-password'") +
                    Input("Email", "email", 100, "email") + Input("Phone (11 digits)", "phone", 11, "tel", extra: "pattern='[0-9]{11}'") +
                    Input("Date of birth", "dob", type: "date") + Pick("Role", "role", "Super Admin", "Zone Admin") +
                    Optional("Zone", "zone", zoneOptions, "None (Super Admin)"), "Create admin")) +
                Panel("Assign or move a Zone Admin", Form("assign", Select("Admin", "admin", admins.Select(r => (r.Text("admin_id"),
                    $"{r.Text("admin_name")} ({r.Text("username")}), {r.Text("zone_name")}"))) + Select("Zone", "zone", zoneOptions), "Assign zone"));
        }
        return html.Page(c, "Marketplace management", content);
    }

    private static string AmountInput(string label) => Input(label, "amount", type: "number", extra: "min='0' step='0.01'");

    private static async Task<IResult> Save(HttpContext c, Database db, Html html)
    {
        if (!db.IsConfigured) return Unavailable(c, html);
        var profile = await Profile(c, db);
        if (profile is null) return Results.Redirect("/denied");
        var ct = c.RequestAborted;
        var f = await c.Request.ReadFormAsync(ct);
        var action = f.Field("action");
        if (action is ("reinstate" or "zone" or "fee" or "create-admin" or "assign") && profile.Text("role") != "Super Admin") return Done(Path, -3, action);
        var admin = Int("@admin_id", UserId(c));
        var super = Int("@super_admin_id", UserId(c));
        Positive(f.Field("business"), out var business);
        Positive(f.Field("customer"), out var customer);
        Positive(f.Field("zone"), out var zone);
        bool amountOk = Amount(f.Field("amount"), out var amount);
        int code = action switch
        {
            "suspend" when business > 0 && f.Size("reason", 255) => await db.ExecuteAsync("dbo.Suspend_Business", ct,
                Int("@business_id", business), admin, Text("@reason", f.Field("reason"), 255)),
            "reinstate" when business > 0 => await db.ExecuteAsync("dbo.Reinstate_Business", ct, Int("@business_id", business), super),
            "issue" when customer > 0 && f.Size("promo", 30) && amountOk && amount > 0 && IsoDate(f.Field("expiry"), out var expiry) &&
                (f.Field("discount_type") == "Fixed amount" || (f.Field("discount_type") == "Percentage" && amount is >= 1 and <= 100)) =>
                await db.ExecuteAsync("dbo.Issue_Voucher", ct, Int("@customer_id", customer), Text("@promo_code", f.Field("promo"), 30),
                    Flag("@is_percentage", f.Field("discount_type") == "Percentage"), Money("@amount", amount), Date("@expiry_date", expiry), admin),
            "blacklist" when customer > 0 && f.Size("reason", 255) => await db.ExecuteAsync("dbo.Blacklist_Customer", ct,
                Int("@customer_id", customer), admin, Text("@reason", f.Field("reason"), 255)),
            "lift" when customer > 0 => await db.ExecuteAsync("dbo.Lift_Customer_Blacklist", ct, Int("@customer_id", customer), admin),
            "zone" when f.Size("name", 50) && amountOk => await db.ExecuteAsync("dbo.Create_Zone", ct, Text("@zone_name", f.Field("name"), 50), Money("@delivery_fee", amount), super),
            "fee" when zone > 0 && amountOk => await db.ExecuteAsync("dbo.Update_Zone_Fee", ct, Int("@zone_id", zone), Money("@new_fee", amount), super),
            "assign" when zone > 0 && Positive(f.Field("admin"), out var target) => await db.ExecuteAsync("dbo.Assign_Admin_Zone", ct, Int("@admin_id", target), Int("@zone_id", zone), super),
            "create-admin" => await CreateAdmin(c, db, f, zone),
            _ => -1
        };
        return Done(Path, code, action);
    }

    private static async Task<int> CreateAdmin(HttpContext c, Database db, IFormCollection f, int zone)
    {
        var phone = f.Field("phone");
        var email = f.Field("email");
        var role = f.Field("role");
        var password = f["password"].ToString();
        if (!f.Size("first", 30) || !f.Size("middle", 30, true) || !f.Size("last", 30) || !f.Size("username", 30) ||
            password.Length is < 1 or > 30 || !f.Size("email", 100) || !System.Net.Mail.MailAddress.TryCreate(email, out var address) || address.Address != email ||
            phone.Length != 11 || !phone.All(char.IsAsciiDigit) || !IsoDate(f.Field("dob"), out var dob) || dob > DateOnly.FromDateTime(DateTime.Today) ||
            role is not ("Super Admin" or "Zone Admin") || (role == "Zone Admin" ? zone <= 0 : f.Field("zone").Length > 0)) return -1;
        return await db.ExecuteAsync("dbo.Create_Admin", c.RequestAborted, Text("@first_name", f.Field("first"), 30),
            Text("@middle_name", f.Field("middle"), 30), Text("@last_name", f.Field("last"), 30), Text("@username", f.Field("username"), 30),
            Text("@password", password, 30), Text("@email", email, 100), Text("@phone", phone, 11, true), Date("@dob", dob),
            Text("@role", role, 20), Id("@zone_id", zone > 0 ? zone : null), Int("@super_admin_id", UserId(c)));
    }
}
