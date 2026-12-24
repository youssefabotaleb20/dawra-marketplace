using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using static Marketplace.Database;
using static Marketplace.Flow;
using static Marketplace.Html;

namespace Marketplace;

public static class Shop
{
    public static void Map(WebApplication app)
    {
        var routes = app.MapGroup("/shop").RequireAuthorization(p => p.RequireRole("Customer"));
        routes.AddEndpointFilter(async (call, next) =>
        {
            var context = call.HttpContext;
            var database = context.RequestServices.GetRequiredService<Database>();
            if (!database.IsConfigured) return Unavailable(context, context.RequestServices.GetRequiredService<Html>());
            var profile = (await database.QueryAsync("SELECT * FROM dbo.h_CustomerProfile(@id)", context.RequestAborted,
                Int("@id", UserId(context)))).SingleOrDefault();
            if (profile?.Text("account_status") != "Active") return Results.Redirect("/denied");
            context.Items["ShopProfile"] = profile;
            return await next(call);
        });
        routes.MapGet("/", Browse);
        routes.MapGet("/business/{id:int}", Business);
        routes.MapGet("/cart", Cart);
        routes.MapPost("/cart", MutateCart);
        routes.MapGet("/cards", Cards);
        routes.MapPost("/cards", AddCard);
        routes.MapPost("/checkout/review", Review);
        routes.MapPost("/checkout/place", Place);
        routes.MapGet("/favorites", Favorites);
        routes.MapPost("/favorites", ToggleFavorite);
        CustomerOrders.Map(routes);
    }

    internal static Row Profile(HttpContext context) => (Row)context.Items["ShopProfile"]!;

    private static async Task<IResult> Browse(HttpContext ctx, Html html, Database db, string? keyword, string? category)
    {
        Row profile = Profile(ctx);
        int zone = profile.Number("active_zone_id");
        var ct = ctx.RequestAborted;
        var categories = await db.QueryAsync("SELECT category FROM dbo.h_ProductCategories ORDER BY category", ct);
        string content = Heading("Shops on your street", "Delivering to " + profile.Text("active_address"), profile.Text("active_zone"));
        if (zone == 0) return html.Page(ctx, "Browse", Heading("Shops on your street", "") + Notice("Choose an active address to see businesses that can deliver to you.") + Link("/customer", "Manage addresses"));
        var term = keyword?.Trim();
        var selection = category?.Trim();
        string Category(string name) => $"<a href='/shop?category={Uri.EscapeDataString(name)}'{(name == selection && string.IsNullOrEmpty(term) ? " aria-current='true'" : "")}>{Encode(name)}</a>";
        content += "<div class='finder'><form method='get' action='/shop' role='search'>" + Input("Business name", "keyword", 100, "search", extra: Value(term)) + "<button>Search</button></form>" +
            "<nav class='categories' aria-label='Product categories'>" +
            $"<a href='/shop'{(string.IsNullOrEmpty(term) && string.IsNullOrEmpty(selection) ? " aria-current='true'" : "")}>Everything</a>" +
            string.Concat(categories.Select(c => Category(c.Text("category")))) + "</nav></div>";
        if (term?.Length > 100 || selection?.Length > 50) return html.Page(ctx, "Browse", content + Notice("That search is too long. Try a shorter name or choose a listed category."), 400);
        List<Row> matches;
        if (!string.IsNullOrEmpty(term))
            matches = await db.QueryAsync("SELECT * FROM dbo.Search_Platform(@id, @keyword) ORDER BY priority, business_name", ct,
                Int("@id", UserId(ctx)), Text("@keyword", term, 100));
        else if (!string.IsNullOrEmpty(selection))
            matches = await db.QueryAsync("SELECT * FROM dbo.Nearby_Businesses_By_Category(@address, @category) ORDER BY same_zone DESC, zone_avg_delivery_time, business_name",
                ct, Int("@address", profile.Number("active_address_id")), Text("@category", selection, 50));
        else
            matches = await db.QueryAsync("SELECT business_id, business_name, zone_name FROM dbo.allBusinessProfiles WHERE status='Active' AND zone_name=@zone ORDER BY business_name",
                ct, Text("@zone", profile.Text("active_zone"), 50));
        if (matches.Count == 0) return html.Page(ctx, "Browse businesses", content + "<p class='empty'>No businesses match. Try another name or category.</p>");
        var details = (await db.QueryAsync("""
            SELECT d.*, p.business_type FROM dbo.allBusinessProfiles p CROSS APPLY dbo.h_BusinessDetails(p.business_id) d WHERE p.status = 'Active';
            """, ct)).ToDictionary(d => d.Number("business_id"));
        var windows = (await db.QueryAsync("""
            SELECT business_id, product_name, category FROM (
                SELECT business_id, name AS product_name, category, ROW_NUMBER() OVER (PARTITION BY business_id ORDER BY product_id) AS place
                FROM dbo.Product WHERE is_available = 1) p
            WHERE place <= 3 ORDER BY business_id, place;
            """, ct)).ToLookup(p => p.Number("business_id"));
        content += "<ul class='street'>" + string.Concat(matches.Where(m => details.ContainsKey(m.Number("business_id"))).Select(m =>
        {
            int id = m.Number("business_id");
            var shop = details[id];
            return $"<li><a class='shop' href='/shop/business/{id}'>{Street.Front(id, shop.Text("business_name"), shop.Text("business_type"), shop.Flag("is_open_now"), windows[id], "strong")}" +
                $"<span class='shop-about'><span>{Encode(shop.Text("description"))}</span>{ShopFacts(shop)}" +
                (shop.Text("zone_name") == profile.Text("active_zone") ? "" : $"<em>In {Encode(shop.Text("zone_name"))}, outside your zone</em>") + "</span></a></li>";
        })) + "</ul>";
        return html.Page(ctx, "Browse businesses", content);
    }

    private static string ShopFacts(Row shop) => $"<span class='facts'><span data-open='{(shop.Flag("is_open_now") ? "yes" : "no")}'>{(shop.Flag("is_open_now") ? "Open now" : "Closed now")}</span>" +
        $"<span>{shop.Number("expected_delivery_time")} min</span>" +
        (shop.GetValueOrDefault("avg_rating") is null ? "<span>No ratings yet</span>" : $"<span>Rated {Encode(Format(shop["avg_rating"]))} by {shop.Number("number_of_ratings")}</span>") + "</span>";

    private static async Task<IResult> Business(HttpContext ctx, Html html, Database db, int id)
    {
        var ct = ctx.RequestAborted;
        var data = (await db.QueryAsync("""
            SELECT d.*, p.business_type, CASE WHEN f.business_id IS NULL THEN 0 ELSE 1 END AS is_favorite
            FROM dbo.h_BusinessDetails(@id) d JOIN dbo.allBusinessProfiles p ON p.business_id = d.business_id
            LEFT JOIN dbo.Favorite_Business f ON f.business_id = d.business_id AND f.customer_id = @customer
            WHERE d.status = 'Active';
            """, ct, Int("@id", id), Int("@customer", UserId(ctx)))).SingleOrDefault();
        if (data is null) return html.Page(ctx, "Business unavailable", Heading("Business unavailable", "Choose an active business from Browse.") + Link("/shop", "Browse businesses"), 404);
        var products = await db.QueryAsync("""
            SELECT p.*, CASE WHEN f.product_id IS NULL THEN 0 ELSE 1 END AS is_favorite FROM dbo.h_BusinessProducts(@id) p
            LEFT JOIN dbo.Favorite_Product f ON f.product_id = p.product_id AND f.customer_id = @customer ORDER BY p.category, p.product_name;
            """, ct, Int("@id", id), Int("@customer", UserId(ctx)));
        var eligible = data.Text("zone_name") == Profile(ctx).Text("active_zone");
        var website = Uri.TryCreate(Street.Website(data.Text("link_website")), UriKind.Absolute, out var url) && url.Scheme is "https" or "http" ? url : null;
        var content = Message(ctx, ("favorite", "Favorites updated.")) + "<div class='shop-top'>" +
            Street.Front(id, data.Text("business_name"), data.Text("business_type"), data.Flag("is_open_now"), products, "h1") +
            $"<div class='shop-details'>{Street.Sign(data.Text("zone_name"))}<p>{Encode(data.Text("description"))}</p>{ShopFacts(data)}" +
            $"<p>{Encode(Hours(data.GetValueOrDefault("opening_hour"), data.GetValueOrDefault("closing_hour")))}</p><div class='actions'>" +
            FavoriteForm(ctx, html, id, "Business", data.Flag("is_favorite"), id) + (website is null ? "" : Link(website.AbsoluteUri, "Visit website", "text-link")) + "</div></div></div>";
        if (!eligible) content += Notice("This business does not serve your active address. Change the address to add its products.");
        if (products.Count == 0) content += "<p class='empty'>No products are currently available.</p>";
        content += "<div class='shelves'>";
        foreach (var group in products.GroupBy(p => p.Text("category")))
            content += $"<section class='shelf'><h2>{Encode(group.Key)}</h2><div class='products'>" + string.Concat(group.Select(p =>
            {
                int product = p.Number("product_id");
                var was = Number(p, "discount_amount") > 0 ? $" <s><span class='hidden'>Before discount </span>{EGP(Number(p, "price"))}</s>" : "";
                var add = eligible ? html.Post(ctx, "/shop/cart", Hidden("action", "add") + Hidden("product_id", product) +
                    Input("Quantity", "quantity", type: "number", extra: "min='1' max='10' value='1' data-stepper") +
                    $"<details><summary>Add a note</summary>{Input("Note for the business", "notes", 255, required: false)}</details>", "Add to cart") : "";
                return $"<article class='product'><div class='product-art'>{Street.Goods(p.Text("product_name"), p.Text("category"))}{FavoriteForm(ctx, html, product, "Product", p.Flag("is_favorite"), id)}</div>" +
                    $"<div class='product-text'><h3>{Encode(p.Text("product_name"))}</h3><p>{Encode(p.Text("description"))}</p><p class='price'>{EGP(Number(p, "final_price"))}{was}</p></div>{add}</article>";
            })) + "</div></section>";
        return html.Page(ctx, data.Text("business_name"), content + "</div>");
    }

    private static async Task<int> ActiveCart(HttpContext ctx, Database db) =>
        (await db.QueryAsync("SELECT dbo.h_MyActiveCart(@id) AS cart_id", ctx.RequestAborted, Int("@id", UserId(ctx)))).Single().Number("cart_id");

    private static async Task<IResult> Cart(HttpContext ctx, Html html, Database db)
    {
        var ct = ctx.RequestAborted;
        var content = Heading("My cart", Profile(ctx).Text("active_address"), Profile(ctx).Text("active_zone")) +
            Message(ctx, ("created", "Cart created."), ("added", "Product added to your cart."), ("removed", "Product removed."),
                ("changed", "The cart changed. Review the new total before placing the order."),
            ("reordered", "The available items of that order were copied into a new cart for the address you chose, and it is now your active address. Review them before checking out."));
        if (Profile(ctx).Number("active_address_id") == 0)
            return html.Page(ctx, "My cart", content + Notice("Choose an active address first.") + Link("/customer", "Manage addresses"));
        int cart = await ActiveCart(ctx, db);
        if (cart == 0) return html.Page(ctx, "My cart", content + Panel("Create a cart for your active address",
            html.Post(ctx, "/shop/cart", Hidden("action", "create"), "Create cart")));
        var items = await db.QueryAsync("SELECT i.*, p.category FROM dbo.h_CartItems(@cart) i JOIN dbo.Product p ON p.product_id = i.product_id ORDER BY i.business_name, i.product_name", ct, Int("@cart", cart));
        if (items.Count == 0) return html.Page(ctx, "My cart", content + Panel("Your cart is empty", Link("/shop", "Find products", "button")));
        content += "<div class='split'><div>";
        foreach (var shop in items.GroupBy(i => i.Number("business_id")))
            content += $"<section class='panel'><h2><a href='/shop/business/{shop.Key}'>{Encode(shop.First().Text("business_name"))}</a></h2><ul class='basket'>" + string.Concat(shop.Select(row =>
                $"<li>{Street.Goods(row.Text("product_name"), row.Text("category"))}<div><strong>{Encode(row.Text("product_name"))}</strong><p>{row.Number("quantity")} × {EGP(Number(row, "unit_price"))}</p>" +
                (row.Text("notes").Length > 0 ? $"<p class='note'>{Encode(row.Text("notes"))}</p>" : "") + $"</div><b>{EGP(Number(row, "line_total"))}</b>" +
                html.Post(ctx, "/shop/cart", Hidden("action", "remove") + Hidden("product_id", row.Number("product_id")), "Remove " + row.Text("product_name"), css: "quiet", content: "Remove") + "</li>")) + "</ul></section>";
        int shops = items.Select(i => i.Number("business_id")).Distinct().Count();
        var cards = await MyCards(ctx, db);
        var vouchers = await db.QueryAsync("SELECT * FROM dbo.h_MyVouchers(@id) ORDER BY expiry_date, promo_code", ct, Int("@id", UserId(ctx)));
        content += "</div><aside>" + Street.Receipt($"<h2>Checkout</h2><dl>{Street.Line("Products", EGP(items.Sum(i => Number(i, "line_total"))), "total")}</dl>" +
            $"<p class='muted'>{(shops == 1 ? "Delivery is" : $"Delivery from {shops} shops is")} added on the next page.</p>" + html.Post(ctx, "/shop/checkout/review", Pick("Payment method", "method", "Cash", "Card", "Wallet") +
            Optional("Saved card", "card", cards.Select(c => (c.Text("card_id"), "•••• " + c.Text("last_four_digits") + ", " + c.Text("card_holder_name"))), "No card") +
            Optional("Voucher", "voucher", vouchers.Select(v => (v.Text("voucher_id"), $"{v.Text("promo_code")}, {(v.Flag("is_percentage") ? $"{Number(v, "amount"):0.##}% off" : $"EGP {Number(v, "amount"):0.##} off")}")), "No voucher"), "Review order") +
            Link("/shop/cards", "Manage saved cards", "text-link")) + "</aside></div>";
        return html.Page(ctx, "My cart", content);
    }

    private static async Task<IResult> MutateCart(HttpContext ctx, Database db)
    {
        var ct = ctx.RequestAborted;
        var form = await ctx.Request.ReadFormAsync(ct);
        var action = form.Field("action");
        int cart = await ActiveCart(ctx, db);
        if (action == "create")
            return Done("/shop/cart", await db.ExecuteAsync("dbo.Create_Cart", ct, Int("@customer_id", UserId(ctx))), "created");
        if (!Positive(form.Field("product_id"), out int product)) return Done("/shop/cart", -1, "added", action == "remove" ? "removed" : "added-item");
        if (action == "remove" && cart > 0)
            return Done("/shop/cart", await db.ExecuteAsync("dbo.Remove_From_Cart", ct, Int("@cart_id", cart), Int("@product_id", product)), "removed");
        if (action != "add" || !Positive(form.Field("quantity"), out int quantity) || quantity > 10 || !form.Size("notes", 255, true))
            return Done("/shop/cart", -1, "added", "added-item");
        if (cart == 0)
        {
            int created = await db.ExecuteAsync("dbo.Create_Cart", ct, Int("@customer_id", UserId(ctx)));
            if (created != 0 && created != -2) return Done("/shop/cart", created, "created");
            cart = await ActiveCart(ctx, db);
            if (cart == 0) return Done("/shop/cart", -4, "added", "added-item");
        }
        var code = await db.ExecuteAsync("dbo.Add_To_Cart", ct, Int("@cart_id", cart), Int("@product_id", product),
            Int("@quantity", quantity), Text("@notes", form.Field("notes"), 255));
        return Done("/shop/cart", code, "added", "added-item");
    }

    private static Task<List<Row>> MyCards(HttpContext ctx, Database db) =>
        db.QueryAsync("SELECT * FROM dbo.h_MyCards(@id) ORDER BY expiration_date DESC", ctx.RequestAborted, Int("@id", UserId(ctx)));

    private static async Task<IResult> Cards(HttpContext ctx, Html html, Database db)
    {
        var saved = await MyCards(ctx, db);
        var fields = Input("Cardholder name", "holder", 100) +
            Input("16-digit card number", "number", 16, "password", extra: "inputmode='numeric' pattern='[0-9]{16}' autocomplete='off'") +
            Input("Expiration date", "expires", type: "date", extra: $"min='{DateTime.Today:yyyy-MM-dd}'");
        return html.Page(ctx, "Saved cards", Heading("Saved cards", "Only the last four digits of saved cards are displayed.") +
            Message(ctx, ("saved", "Card saved.")) + Table("My cards", saved, ("card_holder_name", "Cardholder"), ("last_four_digits", "Last four digits"),
                ("expiration_date", "Expires")) + Panel("Add a card", html.Post(ctx, "/shop/cards", fields, "Save card")));
    }

    private static async Task<IResult> AddCard(HttpContext ctx, Database db)
    {
        var form = await ctx.Request.ReadFormAsync(ctx.RequestAborted);
        string number = form.Field("number");
        if (number.Length != 16 || !number.All(char.IsAsciiDigit) || !form.Size("holder", 100) || !IsoDate(form.Field("expires"), out var expires))
            return Done("/shop/cards", -1, "saved", "saved-card");
        return Done("/shop/cards", await db.ExecuteAsync("dbo.Add_Card", ctx.RequestAborted, Int("@customer_id", UserId(ctx)),
            Text("@card_no", number, 16, true), Text("@card_holder_name", form.Field("holder"), 100), Date("@expiration_date", expires)), "saved", "saved-card");
    }

    private sealed record Quote(int Customer, int Cart, int? Voucher, string Method, int? Card, string Items, decimal Total);

    private static async Task<IResult> Review(HttpContext ctx, Html html, Database db, IDataProtectionProvider protection)
    {
        var form = await ctx.Request.ReadFormAsync(ctx.RequestAborted);
        string method = form.Field("method");
        if (method is not ("Cash" or "Card" or "Wallet")) return Done("/shop/cart", -1, "placed", "checkout");
        int? card = Positive(form.Field("card"), out int cardId) ? cardId : null;
        int? voucher = Positive(form.Field("voucher"), out int voucherId) ? voucherId : null;
        if (method == "Card" && card is null) return Done("/shop/cart", -7, "placed", "checkout");
        if (method != "Card") card = null;
        int cart = await ActiveCart(ctx, db);
        if (cart == 0) return Done("/shop/cart", -9, "placed", "checkout");
        var ct = ctx.RequestAborted;
        if (card is not null && !(await MyCards(ctx, db)).Any(c => c.Number("card_id") == card)) return Done("/shop/cart", -7, "placed", "checkout");
        if (voucher is not null && (await db.QueryAsync("SELECT voucher_id FROM dbo.h_MyVouchers(@id) WHERE voucher_id=@voucher", ct,
            Int("@id", UserId(ctx)), Id("@voucher", voucher))).Count == 0) return Done("/shop/cart", -1, "placed", "checkout");
        var (items, subtotal, fee, discount) = await ReadQuote(ctx, db, cart, voucher);
        if (items.Count == 0) return Done("/shop/cart", -9, "placed", "checkout");
        var groups = items.GroupBy(r => r.Number("business_id")).ToArray();
        var total = subtotal + fee * groups.Length - discount;
        var quote = new Quote(UserId(ctx), cart, voucher, method, card, QuoteItems(items), total);
        string token = protection.CreateProtector("Shop.Checkout.v1").ToTimeLimitedDataProtector().Protect(JsonSerializer.Serialize(quote), TimeSpan.FromMinutes(10));
        var receipt = Street.Receipt("<h2>Your order</h2><dl>" + string.Concat(groups.Select(group =>
            $"<div class='line shop-line'><dt>{Encode(group.First().Text("business_name"))}</dt><dd></dd></div>" +
            string.Concat(group.Select(i => Street.Line($"{i.Number("quantity")} × {i.Text("product_name")}", EGP(Number(i, "line_total")), "sub"))) +
            Street.Line("Delivery", EGP(fee), "sub"))) +
            (discount > 0 ? Street.Line("Voucher", "−" + EGP(discount)) : "") + Street.Line("Total", EGP(total), "total") + Street.Line("Pay by", method) + "</dl>" +
            html.Post(ctx, "/shop/checkout/place", Hidden("quote", token), "Place order"));
        return html.Page(ctx, "Review order", Heading("Review your order", "Delivering to " + Profile(ctx).Text("active_address"), Profile(ctx).Text("active_zone")) +
            $"<div class='review'>{receipt}{Link("/shop/cart", "Back to cart")}</div>");
    }

    private static async Task<(List<Row> Items, decimal Subtotal, decimal Fee, decimal Discount)> ReadQuote(HttpContext ctx, Database db, int cart, int? voucher)
    {
        var ct = ctx.RequestAborted;
        var items = await db.QueryAsync("SELECT * FROM dbo.h_CartItems(@id) ORDER BY business_id, product_id", ct, Int("@id", cart));
        var subtotal = items.Sum(i => Number(i, "line_total"));
        if (subtotal > 99999999.99m) return ([], 0, 0, 0);
        var amounts = (await db.QueryAsync("""
            SELECT delivery_fee, dbo.Calculate_Voucher_Discount(@voucher, @subtotal) AS discount
            FROM dbo.h_ZoneList WHERE zone_id=@zone;
            """, ct, Id("@voucher", voucher), Money("@subtotal", subtotal), Int("@zone", Profile(ctx).Number("active_zone_id")))).Single();
        return (items, subtotal, Number(amounts, "delivery_fee"), Number(amounts, "discount"));
    }

    private static string QuoteItems(List<Row> items) => JsonSerializer.Serialize(items.Select(i => new
    {
        Product = i.Number("product_id"), Business = i.Number("business_id"), Quantity = i.Number("quantity"),
        Price = Number(i, "unit_price"), Notes = i.Text("notes")
    }));

    private static async Task<IResult> Place(HttpContext ctx, Database db, IDataProtectionProvider protection)
    {
        var form = await ctx.Request.ReadFormAsync(ctx.RequestAborted);
        Quote? quote;
        try
        {
            quote = JsonSerializer.Deserialize<Quote>(protection.CreateProtector("Shop.Checkout.v1").ToTimeLimitedDataProtector().Unprotect(form.Field("quote")));
        }
        catch (Exception ex) when (ex is System.Security.Cryptography.CryptographicException or JsonException)
        {
            return Done("/shop/cart", 0, "changed");
        }
        if (quote is null || quote.Customer != UserId(ctx) || quote.Cart != await ActiveCart(ctx, db)) return Done("/shop/cart", 0, "changed");
        var (items, subtotal, fee, discount) = await ReadQuote(ctx, db, quote.Cart, quote.Voucher);
        if (items.Count == 0 || QuoteItems(items) != quote.Items || subtotal + fee * items.Select(i => i.Number("business_id")).Distinct().Count() - discount != quote.Total)
            return Done("/shop/cart", 0, "changed");
        var code = await db.ExecuteAsync("dbo.Checkout_Cart", ctx.RequestAborted, Int("@cart_id", quote.Cart), Id("@voucher_id", quote.Voucher),
            Text("@payment_method", quote.Method, 20), Id("@card_id", quote.Card));
        return code == 0 ? Done("/shop/orders", 0, "placed") : Done("/shop/cart", code, "placed", "checkout");
    }

    private static string FavoriteForm(HttpContext ctx, Html html, int item, string type, bool saved, int? business = null) =>
        html.Post(ctx, "/shop/favorites", Hidden("item_id", item) + Hidden("item_type", type) + Hidden("business_id", business),
            saved ? "Remove from favorites" : "Add to favorites", css: "favorite" + (saved ? " saved" : ""),
            content: Street.Icon("heart") + (type == "Business" ? saved ? "Remove from favorites" : "Add to favorites" : ""));

    private static async Task<IResult> Favorites(HttpContext ctx, Html html, Database db)
    {
        var ct = ctx.RequestAborted;
        var shops = await db.QueryAsync("""
            SELECT b.business_id, b.name AS business_name, b.status FROM dbo.Favorite_Business f
            JOIN dbo.Business b ON b.business_id = f.business_id WHERE f.customer_id = @id ORDER BY b.name;
            """, ct, Int("@id", UserId(ctx)));
        var favorite = await db.QueryAsync("""
            SELECT f.*, p.category, p.business_id FROM dbo.My_Favorites(@id) f JOIN dbo.Product p ON p.product_id = f.product_id ORDER BY f.business_name, f.product_name;
            """, ct, Int("@id", UserId(ctx)));
        var recommended = await db.QueryAsync("""
            SELECT r.*, p.business_id FROM dbo.Recommended_Products(@id) r JOIN dbo.Product p ON p.product_id = r.product_id;
            """, ct, Int("@id", UserId(ctx)));
        string Remove(int item, string type, string name) => html.Post(ctx, "/shop/favorites", Hidden("item_id", item) + Hidden("item_type", type), $"Remove {name} from favorites", css: "quiet", content: "Remove");
        string Shop(Row row, string label) => $"<a href='/shop/business/{row.Number("business_id")}'>{Encode(label)}</a>";
        var content = Heading("Favorites", "Shops and products you saved, and a few to try next.") + Message(ctx, ("favorite", "Favorites updated.")) +
            Panel("Shops", shops.Count == 0 ? "<p class='muted'>No shops saved yet. Open a shop and add it to your favorites.</p>" : "<ul class='basket'>" + string.Concat(shops.Select(s =>
                $"<li>{Street.Icon("shop", "goods")}<div><strong>{(s.Text("status") == "Active" ? Shop(s, s.Text("business_name")) : Encode(s.Text("business_name")))}</strong>{(s.Text("status") == "Active" ? "" : "<p>Unavailable</p>")}</div>{Remove(s.Number("business_id"), "Business", s.Text("business_name"))}</li>")) + "</ul>") +
            Panel("Products", favorite.Count == 0 ? "<p class='muted'>No products saved yet. Tap the heart on a product to keep it here.</p>" : "<ul class='basket'>" + string.Concat(favorite.Select(p =>
                $"<li>{Street.Goods(p.Text("product_name"), p.Text("category"))}<div><strong>{Encode(p.Text("product_name"))}</strong><p>{(p.Flag("is_orderable") ? Shop(p, p.Text("business_name")) : Encode(p.Text("business_name")) + ", unavailable")}</p></div>{Remove(p.Number("product_id"), "Product", p.Text("product_name"))}</li>")) + "</ul>") +
            Panel("Try next", recommended.Count == 0 ? "<p class='muted'>Order something first, and products like it show up here.</p>" : "<ul class='basket'>" + string.Concat(recommended.Select(p =>
                $"<li>{Street.Goods(p.Text("product_name"), p.Text("category"))}<div><strong>{Encode(p.Text("product_name"))}</strong><p>{Shop(p, p.Text("business_name"))}</p></div><b>{EGP(Number(p, "final_price"))}</b></li>")) + "</ul>");
        return html.Page(ctx, "Favorites", content);
    }

    private static async Task<IResult> ToggleFavorite(HttpContext ctx, Database db)
    {
        var form = await ctx.Request.ReadFormAsync(ctx.RequestAborted);
        var type = form.Field("item_type");
        if (type is not ("Business" or "Product") || !Positive(form.Field("item_id"), out int item)) return Done("/shop/favorites", -1, "favorite");
        var code = await db.ExecuteAsync("dbo.Toggle_Favorite", ctx.RequestAborted, Int("@customer_id", UserId(ctx)), Int("@item_id", item), Text("@item_type", type, 20));
        var path = Positive(form.Field("business_id"), out int business) ? $"/shop/business/{business}" : "/shop/favorites";
        return Done(path, code, "favorite");
    }
}
