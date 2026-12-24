using System.Globalization;
using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;

namespace Marketplace;

public sealed class Html(IAntiforgery antiforgery)
{
    public static readonly string[] Roles = ["Customer", "Partner", "Rider", "Admin"];

    public static string Encode(object? value) => WebUtility.HtmlEncode(Convert.ToString(value, CultureInfo.InvariantCulture) ?? "");

    // `content` replaces the plain button label with trusted markup (an icon); `label` is then the button's accessible name.
    public string Post(HttpContext context, string action, string fields, string label, string? confirm = null, string css = "", string? content = null)
    {
        var token = antiforgery.GetAndStoreTokens(context);
        var confirmation = confirm is null ? "" : $" data-confirm='{Encode(confirm)}'";
        return $"<form method='post' action='{Encode(action)}'{confirmation}>" +
            Hidden(token.FormFieldName, token.RequestToken) + fields +
            $"<button type='submit'{(css.Length > 0 ? $" class='{css}'" : "")}{(content is null ? "" : $" aria-label='{Encode(label)}'")}>{content ?? Encode(label)}</button></form>";
    }

    public IResult Page(HttpContext context, string title, string content, int status = 200)
    {
        bool signedIn = context.User.Identity?.IsAuthenticated == true;
        var navigation = signedIn ? Flow.Navigation(context) : "<a href='/#roles'>Log in or register</a>";
        var logout = signedIn ? Post(context, "/logout", "", "Log out", css: "quiet") : "";
        return Results.Content($$"""
        <!doctype html>
        <html lang='en'>
        <head>
          <meta charset='utf-8'>
          <meta name='viewport' content='width=device-width, initial-scale=1'>
          <meta name='theme-color' content='#123c9c'>
          <title>{{Encode(title)}} | Dawra</title>
          <link rel='icon' href='/favicon.svg' type='image/svg+xml'>
          <link rel='preload' href='/fonts/lalezar-latin-400-normal.woff2' as='font' type='font/woff2' crossorigin>
          <link rel='preload' href='/fonts/readex-pro-latin-wght-normal.woff2' as='font' type='font/woff2' crossorigin>
          <link rel='stylesheet' href='/assets/style.css'>
          <script src='/assets/app.js' defer></script>
        </head>
        <body data-role='{{Roles.FirstOrDefault(context.User.IsInRole)}}'>
          <a class='skip' href='#content'>Skip to content</a>
          <aside class='portfolio-note' aria-label='About this site'><p><strong>Portfolio project.</strong> Dawra is not a real delivery service. The shops, people and orders are made up, and no payment is taken.</p></aside>
          <header class='site-header'><div class='header-inner'><a class='brand' href='/' aria-label='Dawra home'>Dawra<span lang='ar' dir='rtl'>دورة</span></a>
          <nav class='main-nav' aria-label='Main navigation'>{{navigation}}</nav>{{logout}}</div></header>
          <main id='content'>{{content}}</main>
          <footer class='site-footer'><p>Dawra (دورة) is Arabic for a round, like the one a rider makes from shop to door.</p><p>Built by a team of five for the Databases I course at the German University in Cairo.</p></footer>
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

    public static string Heading(string title, string description, string zone = "") =>
        $"<div class='page-heading'><div><h1>{Encode(title)}</h1>{(description.Length > 0 ? $"<p>{Encode(description)}</p>" : "")}</div>{Street.Sign(zone)}</div>";

    public static string Table(string title, IEnumerable<Row> rows, params (string Key, string Label)[] columns) => Table(title, rows, null, columns);

    // `bar` names the numeric column that also gets a bar, scaled to the largest value in the table.
    public static string Table(string title, IEnumerable<Row> source, string? bar, params (string Key, string Label)[] columns)
    {
        var rows = source.ToList();
        bool Numeric(string key) => rows.Select(r => r.GetValueOrDefault(key)).FirstOrDefault(v => v is not null) is int or decimal or long;
        var numbers = columns.Where(c => Numeric(c.Key)).Select(c => c.Key).ToHashSet();
        decimal max = bar is null || rows.Count == 0 ? 0 : rows.Max(r => Flow.Number(r, bar));
        string Cell(Row row, string key)
        {
            var value = row.GetValueOrDefault(key);
            var text = key == "status" ? Street.Chip(Format(value)) : Encode(Format(value));
            if (key == bar) return $"<td class='num has-bar'><span>{text}</span>{Street.Bar(Flow.Number(row, key), max)}</td>";
            return $"<td{(numbers.Contains(key) ? " class='num'" : "")}>{text}</td>";
        }
        var body = string.Concat(rows.Select(row => "<tr>" + string.Concat(columns.Select(c => Cell(row, c.Key))) + "</tr>"));
        if (body.Length == 0) return $"<section class='panel' id='{Flow.Slug(title)}'><h2>{Encode(title)}</h2><p class='muted'>No records to show.</p></section>";
        return $"<section class='panel' id='{Flow.Slug(title)}'><h2>{Encode(title)}</h2><div class='table-scroll' role='region' tabindex='0' aria-label='{Encode(title)}'><table><thead><tr>" +
                        string.Concat(columns.Select(c => $"<th scope='col'{(numbers.Contains(c.Key) ? " class='num'" : "")}>{Encode(c.Label)}</th>")) + "</tr></thead><tbody>" + body + "</tbody></table></div></section>";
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
        opening is TimeSpan open && closing is TimeSpan close && open == close ? "Open 24 hours" : $"Open {Format(opening)} to {Format(closing)}";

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
