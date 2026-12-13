using System.Globalization;
using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;

namespace Marketplace;

public sealed class Html(IAntiforgery antiforgery)
{
    public static readonly string[] Roles = ["Customer", "Partner", "Rider", "Admin"];

    public static string Encode(object? value) => WebUtility.HtmlEncode(Convert.ToString(value, CultureInfo.InvariantCulture) ?? "");

    public string Post(HttpContext context, string action, string fields, string label, string? confirm = null)
    {
        var token = antiforgery.GetAndStoreTokens(context);
        var confirmation = confirm is null ? "" : $" data-confirm='{Encode(confirm)}'";
        return $"<form method='post' action='{Encode(action)}'{confirmation}>" +
            Hidden(token.FormFieldName, token.RequestToken) + fields +
            $"<button type='submit'>{Encode(label)}</button></form>";
    }

    public IResult Page(HttpContext context, string title, string content, int status = 200)
    {
        var navigation = context.User.Identity?.IsAuthenticated == true
            ? "<a href='/home'>Workspace</a>" + Flow.Navigation(context) + Post(context, "/logout", "", "Log out")
            : "<a href='/#roles'>Choose a role</a>";
        return Results.Content($$"""
        <!doctype html>
        <html lang='en'>
        <head>
          <meta charset='utf-8'>
          <meta name='viewport' content='width=device-width, initial-scale=1'>
          <title>{{Encode(title)}} · Dawra</title>
          <link rel='stylesheet' href='/assets/style.css'>
          <script src='/assets/app.js' defer></script>
        </head>
        <body data-role='{{Roles.FirstOrDefault(context.User.IsInRole)}}'>
          <a class='skip' href='#content'>Skip to content</a>
          <header class='site-header'><div class='header-inner'><a class='brand' href='/' aria-label='Dawra home'><span class='brand-mark' aria-hidden='true'>↗</span>Dawra</a>
          <nav aria-label='Main navigation'>{{navigation}}</nav></div></header>
          <main id='content'>{{content}}</main>
          <footer><strong>Dawra</strong><span>Team 89 · Databases I</span></footer>
        </body>
        </html>
        """, "text/html; charset=utf-8", statusCode: status);
    }

    public static string Input(string label, string name, int length = 0, string type = "text", bool required = true, string extra = "") =>
        $"<label>{Encode(label)}<input type='{Encode(type)}' name='{Encode(name)}' " +
        (length > 0 ? $"maxlength='{length}' " : "") + (required ? "required " : "") + extra + "></label>";

    public static string Hidden(string name, object? value) => $"<input type='hidden' name='{Encode(name)}' value='{Encode(value)}'>";

    public static string Select(string label, string name, IEnumerable<(string Value, string Label)> options, string? selected = null) =>
        $"<label>{Encode(label)}<select required name='{Encode(name)}'><option value=''>Select an option</option>" +
        string.Concat(options.Select(o => $"<option value='{Encode(o.Value)}'{(o.Value == selected ? " selected" : "")}>{Encode(o.Label)}</option>")) +
        "</select></label>";

    public static string Link(string href, string label, string css = "button secondary") =>
        $"<a href='{Encode(href)}' class='{Encode(css)}'>{Encode(label)}</a>";

    public static string Notice(string? message, bool success = false) => string.IsNullOrEmpty(message) ? "" :
        $"<p class='notice {(success ? "success" : "error")}' role='{(success ? "status" : "alert")}'>{Encode(message)}</p>";

    public static string Heading(string category, string title, string description) =>
        $"<div class='page-heading'><p class='eyebrow'>{Encode(category)}</p><h1>{Encode(title)}</h1><p>{Encode(description)}</p></div>";

    public static string Table(string title, IEnumerable<Row> rows, params (string Key, string Label)[] columns)
    {
        var body = string.Concat(rows.Select(row => "<tr>" + string.Concat(columns.Select(c =>
            $"<td>{Encode(Format(row.GetValueOrDefault(c.Key)))}</td>")) + "</tr>"));
        if (body.Length == 0) return $"<section class='panel' id='{Flow.Slug(title)}'><h2>{Encode(title)}</h2><p class='muted'>No records to show.</p></section>";
        return $"<section class='panel' id='{Flow.Slug(title)}'><h2>{Encode(title)}</h2><div class='table-scroll'><table aria-label='{Encode(title)}'><thead><tr>" +
                        string.Concat(columns.Select(c => $"<th scope='col'>{Encode(c.Label)}</th>")) + "</tr></thead><tbody>" + body + "</tbody></table></div></section>";
    }

    public static string Format(object? value) => value switch
    {
        null => "—",
        decimal number => number.ToString("0.00", CultureInfo.InvariantCulture),
        bool flag => flag ? "Yes" : "No",
        DateTime timestamp => timestamp.TimeOfDay == TimeSpan.Zero ? timestamp.ToString("dd MMM yyyy", CultureInfo.InvariantCulture) : timestamp.ToString("dd MMM yyyy, HH:mm", CultureInfo.InvariantCulture),
        TimeSpan time => time.ToString(@"hh\:mm", CultureInfo.InvariantCulture),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "—"
    };

    public static string Hours(object? opening, object? closing) =>
        opening is TimeSpan open && closing is TimeSpan close && open == close ? "Open 24 hours" : $"Hours {Format(opening)} to {Format(closing)}";

    public static int UserId(HttpContext context) => int.Parse(context.User.FindFirstValue(ClaimTypes.NameIdentifier)!, CultureInfo.InvariantCulture);

    public static string CodeMessage(int code) => code switch
    {
        -1 => "Some details are invalid. Check the form and try again.",
        -2 => "This record already exists. Choose different details.",
        -3 => "You don’t have permission for this action. Check your account or select a record you manage.",
        -4 => "This record’s current status prevents the action. Refresh the page and check its status.",
        -5 => "This business does not serve the active address. Change the address or choose a business in the same zone.",
        -6 => "You can order at most 10 of one product. Lower the quantity.",
        -7 => "This payment could not be made. Choose a valid card, Cash, or a wallet with enough balance.",
        -8 => "No rider is available in this zone. Try again in a few minutes.",
        -9 => "There’s nothing to process. Check the selected record and try again.",
        _ => "The action couldn’t be completed. Refresh the page and try again."
    };
}
