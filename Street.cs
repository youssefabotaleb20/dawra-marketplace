using System.Globalization;
using static Marketplace.Html;

namespace Marketplace;

// The drawn parts of the site: street signs, shopfronts, product drawings, the delivery road and receipts.
internal static class Street
{
    private static readonly Dictionary<string, string> ArabicZones = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Maadi"] = "المعادي", ["Zamalek"] = "الزمالك", ["New Cairo"] = "القاهرة الجديدة", ["Heliopolis"] = "مصر الجديدة"
    };

    // First match wins, so specific names come before general categories.
    private static readonly (string Word, string Drawing)[] Drawings =
    [
        ("koshary", "koshary"), ("pepperoni", "pepperoni"), ("pudding", "pudding"), ("tiramisu", "cake"), ("ice cream", "icecream"),
        ("konafa", "konafa"), ("basbousa", "cake"), ("feteer", "pastry"), ("hawawshi", "hawawshi"), ("sanitizer", "sanitizer"), ("mask", "mask"),
        ("sandwich", "sandwich"), ("burger", "sandwich"), ("pizza", "pizza"), ("sushi", "sushi"), ("roll", "sushi"), ("soup", "soup"), ("grill", "grill"),
        ("kebab", "grill"), ("vitamin", "vitamins"), ("painkiller", "pills"), ("medicine", "pills"), ("hygiene", "sanitizer"),
        ("dessert", "cake"), ("bak", "pastry")
    ];

    public static string Icon(string name, string css = "icon") => $"<svg class='{css}' aria-hidden='true'><use href='/images/ui.svg#{name}'/></svg>";

    public static string Goods(string product, string category, string css = "goods")
    {
        var words = $"{product} {category}";
        var drawing = Drawings.FirstOrDefault(d => words.Contains(d.Word, StringComparison.OrdinalIgnoreCase)).Drawing ?? "bag";
        return $"<svg class='{css}' aria-hidden='true'><use href='/images/goods.svg#{drawing}'/></svg>";
    }

    // A Cairo street sign. Zones the site has no Arabic name for show the English one alone.
    public static string Sign(string zone) => zone.Length == 0 ? "" :
        $"<p class='sign'>{Encode(zone)}{(ArabicZones.TryGetValue(zone, out var arabic) ? $"<span lang='ar' dir='rtl'>{arabic}</span>" : "")}</p>";

    public static string Chip(string status) => $"<span class='chip' data-status='{Flow.Slug(status)}'>{Encode(status)}</span>";

    private static string Tone(int id, string type) => type == "Pharmacy" ? "green" : (id % 3) switch { 1 => "red", 2 => "blue", _ => "yellow" };

    // The front of a shop: name board, awning and a window with up to three products. A closed shop has its shutter down.
    public static string Front(int id, string name, string type, bool open, IEnumerable<Row> window, string tag = "span") =>
        $"<span class='front' data-tone='{Tone(id, type)}'><{tag} class='front-name'>{Encode(name)}</{tag}><span class='awning' aria-hidden='true'></span>" +
        $"<span class='window' aria-hidden='true'>{string.Concat(window.Take(3).Select(p => Goods(p.Text("product_name"), p.Text("category"))))}" +
        $"<span class='shutter{(open ? "" : " down")}'></span></span></span>";

    // Where one part of an order is on its way from the shop to the door. The rider drives in from the previous step when the page opens.
    public static string Road(string status, object? placed, object? assigned, object? pickedUp, object? delivered)
    {
        string[] labels = ["Placed", "Rider assigned", "Picked up", "Delivered"];
        object?[] times = [placed, assigned, pickedUp, delivered];
        int reached = status switch { "Placed" => 0, "Assigned" => 1, "Picked Up" => 2, "Delivered" => 3, _ => -1 };
        var steps = string.Concat(labels.Select((label, i) =>
        {
            string css = status == "Delivered" || i < reached ? "done" : i == reached ? "now" : "";
            string current = i == reached ? " aria-current='step'" : "";
            string time = times[i] is DateTime at ? $"<small>{at.ToString("dd MMM, HH:mm", CultureInfo.InvariantCulture)}</small>" : "";
            return $"<li class='{css}'{current}>{Encode(label)}{time}</li>";
        }));
        return $"<div class='road' data-step='{reached}'><div class='road-scene' aria-hidden='true'>{Icon("shop", "road-shop")}{Icon("door", "road-door")}" +
            (reached >= 1 ? $"<div class='road-lane'>{Icon("scooter", "scooter")}</div>" : "") + "</div>" +
            $"<ol class='road-steps' aria-label='Progress: {Encode(status)}'>{steps}</ol></div>";
    }

    public static string Line(string label, string value, string css = "") =>
        $"<div class='line {css}'><dt>{Encode(label)}</dt><dd>{Encode(value)}</dd></div>";

    public static string Receipt(string body) => $"<div class='receipt'>{body}</div>";

    // A bar behind a report number. SVG attributes are used because the Content-Security-Policy blocks inline styles.
    public static string Bar(decimal value, decimal max) => max <= 0 ? "" :
        $"<svg class='bar' aria-hidden='true'><rect class='bar-fill' width='{(value / max * 100).ToString("0.#", CultureInfo.InvariantCulture)}%' height='100%'/></svg>";

    // Businesses may save a website without a scheme (the sample data does), so add one instead of treating it as invalid.
    public static string Website(string saved) => saved.Length == 0 || saved.Contains("://") ? saved : "https://" + saved;
}
