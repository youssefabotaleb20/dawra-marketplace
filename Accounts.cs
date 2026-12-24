using System.Globalization;
using System.Net.Mail;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using static Marketplace.Html;

namespace Marketplace;

public static class Accounts
{
    private static string? Role(string input) => Roles.FirstOrDefault(role => role.Equals(input, StringComparison.OrdinalIgnoreCase));

    public static void Map(WebApplication app)
    {
        app.MapGet("/", Landing.Page);
        app.MapGet("/login/{role}", (HttpContext context, Html html, string role, bool? registered) =>
            Role(role) is { } selected ? Login(context, html, selected, registered: registered == true) : Results.NotFound());
        app.MapPost("/login/{role}", SignIn).RequireRateLimiting("account");
        app.MapGet("/register/{role}", (HttpContext context, Html html, Database database, string role) =>
            RegisterPage(context, html, database, role));
        app.MapPost("/register/{role}", Register).RequireRateLimiting("account");
        app.MapPost("/logout", async (HttpContext context) =>
        {
            await context.SignOutAsync();
            return Results.Redirect("/");
        }).RequireAuthorization();
    }

    private static IResult Login(HttpContext context, Html html, string role, string? error = null, bool registered = false, int status = 200, string username = "")
    {
        if (context.User.Identity?.IsAuthenticated == true) return Results.Redirect("/home");
        var fields = Input("Username", "username", 30, extra: "autocomplete='username' " + Flow.Value(username)) +
            Input("Password", "password", 30, "password", extra: "autocomplete='current-password'");
        var form = html.Post(context, $"/login/{role}", fields, "Log in");
        var register = role == "Admin" ? "" : $"<p>New here? {Link($"/register/{role}", "Create an account", "text-link")}</p>";
        var others = string.Concat(Roles.Where(other => other != role).Select(other => Link($"/login/{other}", other, "text-link")));
        return html.Page(context, $"{role} login", "<section class='auth panel'>" +
            Heading($"{role} log in", "") + Notice(error) +
            Notice(registered ? "Account created. You can log in now." : null, true) +
            form + $"{register}<p class='other-roles'>Not a {role.ToLowerInvariant()}? Log in as {others}</p></section>", status);
    }

    private static async Task<IResult> SignIn(HttpContext context, Html html, Database database, string role)
    {
        if (Role(role) is not { } selected) return Results.NotFound();
        if (context.User.Identity?.IsAuthenticated == true) return Results.Redirect("/home");
        var form = await context.Request.ReadFormAsync(context.RequestAborted);
        var username = form["username"].ToString().Trim();
        var password = form["password"].ToString();
        if (username.Length is < 1 or > 30 || password.Length is < 1 or > 30)
            return Login(context, html, selected, "Enter a username and password of up to 30 characters.", status: 400, username: username);
        if (!database.IsConfigured) return Login(context, html, selected, "The database connection has not been configured.", status: 503);
        // The function name comes from the closed list of supported roles.
        var rows = await database.QueryAsync($"""
            SELECT CASE WHEN dbo.{selected}LoginValidation(@username, @password) = 1
                        THEN dbo.h_GetUserId(@username) END AS user_id;
            """, context.RequestAborted, Database.Text("@username", username, 30), Database.Text("@password", password, 30));
        if (rows.Single().GetValueOrDefault("user_id") is not int id)
            return Login(context, html, selected, "Wrong username or password.", status: 401, username: username);
        var claims = new[] { new Claim(ClaimTypes.NameIdentifier, id.ToString(CultureInfo.InvariantCulture)),
            new Claim(ClaimTypes.Name, username), new Claim(ClaimTypes.Role, selected) };
        await context.SignInAsync(new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)));
        return Results.Redirect("/home");
    }

    private static async Task<IResult> RegisterPage(HttpContext context, Html html, Database database, string role, string? error = null, int status = 200)
    {
        if (Role(role) is not { } selected || selected == "Admin") return Results.NotFound();
        if (context.User.Identity?.IsAuthenticated == true) return Results.Redirect("/home");
        // After an error, keep everything the person typed except the password.
        string Kept(string key) => HttpMethods.IsPost(context.Request.Method) ? context.Request.Form[key].ToString() : "";
        string Input(string label, string name, int length = 0, string type = "text", bool required = true, string extra = "") =>
            Html.Input(label, name, length, type, required, extra + (type == "password" ? "" : " " + Flow.Value(Kept(name))));
        var fields = Input("First name", "first_name", 30) + Input("Middle name", "middle_name", 30, required: false) +
            Input("Last name", "last_name", 30) + Input("Username", "username", 30, extra: "autocomplete='username'") +
            Input("Password", "password", 30, "password", extra: "autocomplete='new-password'") +
            Input("Email", "email", 100, "email") + Input("Phone", "phone", 11, "tel", extra: "pattern='[0-9]{11}' inputmode='numeric'") +
            Input("Date of birth", "dob", type: "date", required: false);
        if (selected == "Rider")
        {
            var zones = database.IsConfigured
                ? await database.QueryAsync("SELECT zone_id, zone_name FROM dbo.h_ZoneList ORDER BY zone_name", context.RequestAborted)
                : [];
            fields += Input("Vehicle type", "vehicle_type", 30) + Input("Plate number", "plate_no", 15) +
                Input("License number", "license_no", 20) + Select("Delivery zone", "zone_id", zones.Select(z => (z.Text("zone_id"), z.Text("zone_name"))), Kept("zone_id"));
            if (zones.Count == 0) error ??= "A delivery zone is required. Registration opens once an admin adds a zone.";
        }
        return html.Page(context, $"{selected} registration", "<section class='auth panel'>" +
            Heading($"Register as a {selected.ToLowerInvariant()}", "") + Notice(error) +
            html.Post(context, $"/register/{selected}", fields, "Register") +
            $"<div class='actions'>{Link($"/login/{selected}", "Already registered? Log in")}</div></section>", status);
    }

    private static async Task<IResult> Register(HttpContext context, Html html, Database database, string role)
    {
        if (Role(role) is not { } selected || selected == "Admin") return Results.NotFound();
        if (context.User.Identity?.IsAuthenticated == true) return Results.Redirect("/home");
        var form = await context.Request.ReadFormAsync(context.RequestAborted);
        string Field(string key) => form[key].ToString().Trim();
        bool Size(string key, int max) => Field(key).Length > 0 && Field(key).Length <= max;
        var password = form["password"].ToString();
        var dob = Field("dob");
        DateOnly? birthday = DateOnly.TryParseExact(dob, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : null;
        if (!Size("first_name", 30) || !Size("last_name", 30) || Field("middle_name").Length > 30 ||
            !Size("username", 30) || password.Length is < 1 or > 30 || !Size("email", 100) ||
            !MailAddress.TryCreate(Field("email"), out var email) || email.Address != Field("email") ||
            Field("phone").Length != 11 || !Field("phone").All(char.IsAsciiDigit) ||
            (dob.Length != 0 && (birthday is null || birthday > DateOnly.FromDateTime(DateTime.Today))))
            return await RegisterPage(context, html, database, selected, "Check the required fields, email, date of birth and 11-digit phone number.", 400);
        if (!database.IsConfigured) return await RegisterPage(context, html, database, selected, "The database connection has not been configured.", 503);
        var args = new List<Microsoft.Data.SqlClient.SqlParameter>
        {
            Database.Text("@first_name", Field("first_name"), 30), Database.Text("@middle_name", Field("middle_name"), 30),
            Database.Text("@last_name", Field("last_name"), 30), Database.Text("@username", Field("username"), 30),
            Database.Text("@password", password, 30), Database.Text("@email", Field("email"), 100),
            Database.Text("@phone", Field("phone"), 11, true), Database.Date("@dob", birthday)
        };
        if (selected == "Rider")
        {
            if (!Size("vehicle_type", 30) || !Size("plate_no", 15) || !Size("license_no", 20) ||
                !int.TryParse(Field("zone_id"), out var zoneId) || zoneId <= 0)
                return await RegisterPage(context, html, database, selected, "Choose a zone and enter the vehicle, plate and license details.", 400);
            args.AddRange([Database.Text("@vehicle_type", Field("vehicle_type"), 30), Database.Text("@plate_no", Field("plate_no"), 15),
                Database.Text("@license_no", Field("license_no"), 20), Database.Int("@zone_id", zoneId)]);
        }
        var code = await database.ExecuteAsync($"dbo.{selected}_Register", context.RequestAborted, args.ToArray());
        return code == 0 ? Results.Redirect($"/login/{selected}?registered=true") :
            await RegisterPage(context, html, database, selected, code == -2 ? "A username, email, plate or license is already registered. Check your details." : CodeMessage(code), 400);
    }
}
