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
        string content = Heading("Customer", "Browse businesses", "Find a business by name or product category.");
        if (zone == 0) return html.Page(ctx, "Browse", content + Notice("Choose an active address to see businesses that can deliver to you.") + Link("/customer", "Manage addresses"));
        content += "<div class='role-grid'>" + Panel("Search by name", "<form method='get' action='/shop'>" +
            Input("Business name", "keyword", 100, extra: Value(keyword)) + "<button>Search</button></form>") +
            Panel("Browse by category", "<form method='get' action='/shop'>" +
                Select("Product category", "category", Options(categories, "category", "category"), category) + "<button>Browse</button></form>") + "</div>";
        var term = keyword?.Trim();
        var selection = category?.Trim();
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
        var cards = matches.Select(b => Panel(b.Text("business_name"),
            (b.Text("zone_name").Length == 0 ? "" : $"<p>{Encode(b.Text("zone_name"))}</p>") +
            Link($"/shop/business/{b.Number("business_id")}", "View business")));
        content += matches.Count == 0 ? Notice("No businesses match. Try another name or category.") : $"<div class='role-grid'>{string.Concat(cards)}</div>";
        return html.Page(ctx, "Browse businesses", content);
    }

    private static async Task<IResult> Business(HttpContext ctx, Html html, Database db, int id)
    {
        var ct = ctx.RequestAborted;
        var data = (await db.QueryAsync("""
            SELECT d.*, r.ratings_count FROM dbo.h_BusinessDetails(@id) d
            JOIN dbo.BusinessRatingsSummary r ON r.business_id = d.business_id
            WHERE d.status = 'Active';
            """, ct, Int("@id", id))).SingleOrDefault();
        if (data is null) return html.Page(ctx, "Business unavailable", Heading("Browse", "Business unavailable", "Choose an active business from Browse."), 404);
        var products = await db.QueryAsync("SELECT * FROM dbo.h_BusinessProducts(@id) ORDER BY category, product_name", ct, Int("@id", id));
        var eligible = data.Text("zone_name") == Profile(ctx).Text("active_zone");
        var content = Heading(data.Text("zone_name"), data.Text("business_name"), data.Text("description")) +
            Message(ctx, ("favorite", "Favorites updated.")) + Panel("Business information",
                $"<p class='status'>{(data.Flag("is_open_now") ? "Open now" : "Closed now")}</p>" +
                $"<p>{Encode(Hours(data.GetValueOrDefault("opening_hour"), data.GetValueOrDefault("closing_hour")))}</p>" +
                $"<p>Rating {Encode(Format(data.GetValueOrDefault("avg_rating")))} · {data.Number("ratings_count")} ratings</p>" +
                $"<p>Estimated delivery {data.Number("expected_delivery_time")} min</p>" + FavoriteForm(ctx, html, id, "Business", id));
        if (Uri.TryCreate(data.Text("link_website"), UriKind.Absolute, out var website) && website.Scheme is "https" or "http")
            content += Link(website.AbsoluteUri, "Business website");
        if (!eligible) content += Notice("This business does not serve your active address. Change the address to add its products.");
        content += "<h2>Available products</h2><div class='role-grid'>" + string.Concat(products.Select(p =>
        {
            int product = p.Number("product_id");
            var add = eligible ? html.Post(ctx, "/shop/cart", Hidden("action", "add") + Hidden("product_id", product) +
                Input("Quantity", "quantity", type: "number", extra: "min='1' max='10' value='1'") +
                Input("Note for the business", "notes", 255, required: false), "Add to cart") : "";
            return Panel(p.Text("product_name"), $"<p>{Encode(p.Text("description"))}</p>" +
                $"<p><strong>{EGP(Number(p, "final_price"))}</strong></p>" + add + FavoriteForm(ctx, html, product, "Product", id));
        })) + "</div>";
        if (products.Count == 0) content += "<p>No products are currently available.</p>";
        return html.Page(ctx, data.Text("business_name"), content);
    }

    private static async Task<int> ActiveCart(HttpContext ctx, Database db) =>
        (await db.QueryAsync("SELECT dbo.h_MyActiveCart(@id) AS cart_id", ctx.RequestAborted, Int("@id", UserId(ctx)))).Single().Number("cart_id");

    private static async Task<IResult> Cart(HttpContext ctx, Html html, Database db)
    {
        var ct = ctx.RequestAborted;
        var content = Heading("Customer", "My cart", "Review your items and choose how to pay.") +
            Message(ctx, ("created", "Cart created."), ("added", "Product added to your cart."), ("removed", "Product removed."),
                ("changed", "The cart changed. Review the new total before placing the order."),
            ("reordered", "The available items of that order were copied into a new cart for the address you chose, and it is now your active address. Review them before checking out."));
        if (Profile(ctx).Number("active_address_id") == 0)
            return html.Page(ctx, "My cart", content + Notice("Choose an active address first.") + Link("/customer", "Manage addresses"));
        int cart = await ActiveCart(ctx, db);
        if (cart == 0) return html.Page(ctx, "My cart", content + Panel("Create a cart for your active address",
            html.Post(ctx, "/shop/cart", Hidden("action", "create"), "Create cart")));
        var items = await db.QueryAsync("SELECT * FROM dbo.h_CartItems(@cart) ORDER BY business_name, product_name", ct, Int("@cart", cart));
        if (items.Count == 0) return html.Page(ctx, "My cart", content + Panel("Your cart is empty", Link("/shop", "Find products", "button")));
        foreach (var row in items)
            content += Panel(row.Text("product_name"), $"<p>{row.Number("quantity")} × {EGP(Number(row, "unit_price"))} · {Encode(row.Text("business_name"))}</p>" +
                $"<p>{Encode(row.Text("notes"))}</p>" + html.Post(ctx, "/shop/cart", Hidden("action", "remove") + Hidden("product_id", row.Number("product_id")), "Remove item"));
        var cards = await MyCards(ctx, db);
        var vouchers = await db.QueryAsync("SELECT * FROM dbo.h_MyVouchers(@id) ORDER BY expiry_date, promo_code", ct, Int("@id", UserId(ctx)));
        content += Panel("Payment", html.Post(ctx, "/shop/checkout/review", Pick("Payment method", "method", "Cash", "Card", "Wallet") +
            Optional("Saved card", "card", cards.Select(c => (c.Text("card_id"), "•••• " + c.Text("last_four_digits") + " · " + c.Text("card_holder_name"))), "No card") +
            Optional("Voucher", "voucher", Options(vouchers, "voucher_id", "promo_code"), "No voucher"), "Review order") +
            Link("/shop/cards", "Manage saved cards"));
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
        return html.Page(ctx, "Saved cards", Heading("Customer", "Saved cards", "Only the last four digits of saved cards are displayed.") +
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
        var totals = string.Concat(groups.Select(group => Panel(group.First().Text("business_name"),
            $"<p>Products {EGP(group.Sum(i => Number(i, "line_total")))}</p><p>Delivery {EGP(fee)}</p>")));
        var summary = Panel("Order total", $"<p>Products {EGP(subtotal)}<br>Delivery {EGP(fee * groups.Length)}<br>Voucher discount −{EGP(discount)}</p>" +
            $"<p><strong>{EGP(total)}</strong> · {Encode(method)}</p>" +
            html.Post(ctx, "/shop/checkout/place", Hidden("quote", token), "Place order"));
        return html.Page(ctx, "Review order", Heading("Checkout", "Review your order", Profile(ctx).Text("active_address")) + totals + summary + Link("/shop/cart", "Back to cart"));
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

    private static string FavoriteForm(HttpContext ctx, Html html, int item, string type, int? business = null) =>
        html.Post(ctx, "/shop/favorites", Hidden("item_id", item) + Hidden("item_type", type) + Hidden("business_id", business), "Toggle favorite");

    private static async Task<IResult> Favorites(HttpContext ctx, Html html, Database db)
    {
        var ct = ctx.RequestAborted;
        var favorite = await db.QueryAsync("SELECT * FROM dbo.My_Favorites(@id) ORDER BY business_name, product_name", ct, Int("@id", UserId(ctx)));
        var recommended = await db.QueryAsync("SELECT * FROM dbo.Recommended_Products(@id)", ct, Int("@id", UserId(ctx)));
        var content = Heading("Customer", "Favorites", "See saved products and recommendations from your order history.") +
            Message(ctx, ("favorite", "Favorites updated."));
        if (favorite.Count == 0) content += Panel("Favorite products", "<p>No products saved yet.</p>");
        foreach (var p in favorite)
            content += Panel(p.Text("product_name"), $"<p>{Encode(p.Text("business_name"))} · {(p.Flag("is_orderable") ? "Available" : "Unavailable")}</p>" +
                html.Post(ctx, "/shop/favorites", Hidden("item_id", p.Number("product_id")) + Hidden("item_type", "Product"), "Remove favorite"));
        content += Table("Recommended products", recommended, ("product_name", "Product"), ("business_name", "Business"), ("category", "Category"), ("final_price", "Price (EGP)"));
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
