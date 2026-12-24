using System.Data;
using System.Globalization;
using Microsoft.Data.SqlClient;
using static Marketplace.Html;

namespace Marketplace;

internal static class Flow
{
    public static string Field(this IFormCollection form, string key) => form[key].ToString().Trim();
    public static bool Size(this IFormCollection form, string key, int max, bool optional = false) =>
        form.Field(key).Length <= max && (optional || form.Field(key).Length > 0);
    public static bool Positive(string? value, out int number) => int.TryParse(value, out number) && number > 0;
    public static bool IsoDate(string? value, out DateOnly date) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    public static bool Amount(string? value, out decimal amount) =>
        decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out amount) &&
        amount is >= 0 and <= 99999999.99m && decimal.Round(amount, 2) == amount;
    public static SqlParameter Id(string key, int? value) => new(key, SqlDbType.Int) { Value = (object?)value ?? DBNull.Value };
    public static SqlParameter Money(string key, decimal value) => new(key, SqlDbType.Decimal) { Precision = 10, Scale = 2, Value = value };
    public static SqlParameter Time(string key, TimeOnly? value) => new(key, SqlDbType.Time) { Value = (object?)value?.ToTimeSpan() ?? DBNull.Value };
    public static string Panel(string title, string body) => $"<section class='panel' id='{Slug(title)}'><h2>{Encode(title)}</h2>{body}</section>";
    public static string Slug(string title) => new string(title.ToLowerInvariant().Select(ch => char.IsAsciiLetterOrDigit(ch) ? ch : '-').ToArray()).Trim('-');
    public static string JumpLinks(params string[] titles) =>
        "<nav class='jump' aria-label='On this page'>" + string.Concat(titles.Select(t => $"<a href='#{Slug(t)}'>{Encode(t)}</a>")) + "</nav>";

    public static string Value(object? value) => $"value='{Encode(value)}'";
    public static string EGP(decimal value) => $"EGP {value.ToString("0.00", CultureInfo.InvariantCulture)}";
    public static string OrderList(IEnumerable<Row> orders) => "<ul class='order-list'>" + string.Concat(orders.Select(o =>
        $"<li><a href='/shop/orders/{o.Number("order_id")}'><strong>Order {o.Number("order_id")}</strong><span>{Encode(Format(o.GetValueOrDefault("order_date")))}</span>" +
        $"<span>{Encode(o.Text("zone_name"))}</span>{Street.Chip(o.Text("status"))}<b>{EGP(Number(o, "total_amount"))}</b></a></li>")) + "</ul>";
    public static decimal Number(Row row, string key) => Convert.ToDecimal(row.GetValueOrDefault(key), CultureInfo.InvariantCulture);
    public static IEnumerable<(string Value, string Label)> Options(IEnumerable<Row> rows, string value, string label) =>
        rows.Select(row => (row.Text(value), row.Text(label)));
    public static string Pick(string label, string name, params string[] values) => Select(label, name, values.Select(value => (value, value)));
    public static string Optional(string label, string name, IEnumerable<(string Value, string Label)> options, string emptyLabel) =>
        $"<label>{Encode(label)}<select name='{Encode(name)}'><option value=''>{Encode(emptyLabel)}</option>" +
        string.Concat(options.Select(o => $"<option value='{Encode(o.Value)}'>{Encode(o.Label)}</option>")) + "</select></label>";
    // On success the page shows the message of `success`; on failure it shows the message for `about` (defaults to `success`) and the code.
    public static IResult Done(string path, int code, string success = "saved", string? about = null) =>
        Results.Redirect($"{path}{(path.Contains('?') ? '&' : '?')}result=" + (code == 0 ? Uri.EscapeDataString(success)
            : code.ToString(CultureInfo.InvariantCulture) + "&about=" + Uri.EscapeDataString(about ?? success)));
    public static string Message(HttpContext context, params (string Key, string Message)[] messages)
    {
        var result = context.Request.Query["result"].ToString();
        foreach (var option in messages)
            if (option.Key == result) return Notice(option.Message, true);
        return int.TryParse(result, out int code) && code is >= -9 and <= -1 ? Notice(Messages.For(context.Request.Query["about"].ToString(), code)) : "";
    }
    public static IResult Unavailable(HttpContext context, Html html) => html.Page(context, "Database connection required",
        Heading("Database connection required", "Configure SQL Server, then reopen this page.") + Link("/", "Back to start"), 503);

    public static string Navigation(HttpContext context)
    {
        static string Item(string href, string icon, string label) => $"<a href='{href}'>{Street.Icon(icon)}<span>{label}</span></a>";
        if (context.User.IsInRole("Customer")) return Item("/customer", "home", "Account") + Item("/shop", "shop", "Browse") + Item("/shop/cart", "cart", "Cart") +
            Item("/shop/orders", "orders", "Orders") + Item("/shop/favorites", "heart", "Favorites");
        if (context.User.IsInRole("Partner")) return Item("/partner", "shop", "My business") + Item("/partner/manage", "edit", "Manage") + Item("/partner/reports", "chart", "Reports");
        if (context.User.IsInRole("Rider")) return Item("/rider", "home", "Deliveries") + Item("/rider/reports", "chart", "Reports");
        if (context.User.IsInRole("Admin")) return Item("/admin", "home", "Overview") + Item("/admin/manage", "edit", "Manage") + Item("/admin/reports", "chart", "Reports");
        return "";
    }
}
