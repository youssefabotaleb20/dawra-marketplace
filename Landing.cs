using static Marketplace.Html;

namespace Marketplace;

// The public front page: a neighbourhood map where one order goes out with two riders.
internal static class Landing
{
    private static string Shop(int x, int y, string tone, string name, string goods, string arabic) => $"""
        <g transform='translate({x} {y})' class='map-shop {tone}'>
          <path class='wall' d='M-62 -92H62V0H-62z'/><path class='glass' d='M-50 -44H16V-8H-50z'/><path class='entry' d='M26 -46H50V0H26z'/>
          <use href='/images/goods.svg#{goods}' x='-40' y='-46' width='38' height='38'/>
          <path class='stripe' d='M-68 -64H68V-50a8.500 8.500 0 01-17 0 8.500 8.500 0 01-17 0 8.500 8.500 0 01-17 0 8.500 8.500 0 01-17 0 8.500 8.500 0 01-17 0 8.500 8.500 0 01-17 0 8.500 8.500 0 01-17 0 8.500 8.500 0 01-17 0z'/>
          <path class='stripe-white' d='M-51 -64h17v14a8.500 8.500 0 01-17 0zM-17 -64h17v14a8.500 8.500 0 01-17 0zM17 -64h17v14a8.500 8.500 0 01-17 0zM51 -64h17v14a8.500 8.500 0 01-17 0z'/>
          <text y='-72' text-anchor='middle' lang='ar'>{arabic}</text>
          <g class='map-label' transform='translate(0 -112)'><rect x='-88' y='-20' width='176' height='34' rx='5'/><text y='5' text-anchor='middle'>{name}</text></g>
        </g>
        """;

    private static string Rider(string id, string tone) => $"""
        <g class='map-rider {tone}' id='{id}'>
          <g class='map-scooter'><use href='/images/ui.svg#scooter' x='-46' y='-66' width='92' height='71'/></g>
          <g class='map-bubble'><rect x='-62' y='-106' width='124' height='32' rx='5'/><path d='M-8 -75h16l-8 9z'/><text y='-84' text-anchor='middle'>On the way</text></g>
        </g>
        """;

    private static readonly string Hero = $"""
        <section class='hero' aria-labelledby='hero-title'>
          <div class='hero-copy'>
            <h1 id='hero-title'>Your whole street in one cart</h1>
            <p>Order from the restaurants and pharmacies in your zone, pay once, and follow each delivery to your door.</p>
            <div class='actions'><a class='button taxi' href='/login/customer'>Log in to order</a><a class='text-link' href='/register/customer'>Create an account</a></div>
          </div>
          <div class='hero-map'>
            <svg viewBox='0 0 1440 860' preserveAspectRatio='xMaxYMid slice' role='img' aria-label='A map of the neighbourhood. One order leaves a restaurant and a pharmacy with two riders, and both arrive at the same door.'>
              <image href='/images/map.svg' width='1440' height='860'/>
              <path id='route-a' class='route yellow' pathLength='1' d='M800 250L1023 413A46 46 0 0 0 1060 486V630H1112'/>
              <path id='route-b' class='route green' pathLength='1' d='M1320 250V630H1276'/>
              {Shop(800, 236, "yellow", "Koshary El Tahrir", "koshary", "كشري")}
              {Shop(1320, 236, "green", "Seif Pharmacy", "pills", "صيدلية")}
              <g id='map-door' transform='translate(1194 736)'><use href='/images/ui.svg#door' x='-39' y='-90' width='78' height='90'/>
                <g class='parcel yellow'><path d='M-74 -30h30V0h-30z'/><path class='tape' d='M-74 -20h30'/></g><g class='parcel green'><path d='M44 -30h30V0H44z'/><path class='tape' d='M44 -20h30'/></g></g>
              {Rider("rider-a", "yellow")}{Rider("rider-b", "green")}
            </svg>
            <button type='button' class='map-toggle' hidden>Pause</button>
          </div>
        </section>
        """;

    private static readonly string Split = $"""
        <section class='how' aria-labelledby='how-title'>
          <div class='printer'><div class='slot' aria-hidden='true'></div><div class='paper'>{Street.Receipt("<dl><div class='line shop-line'><dt>Koshary El Tahrir</dt><dd></dd></div>" +
              Street.Line("2 × Koshary Large", "EGP 120.00", "sub") + Street.Line("Delivery", "EGP 20.00", "sub") +
              "<div class='line shop-line'><dt>Seif Pharmacy</dt><dd></dd></div>" + Street.Line("1 × Vitamin C", "EGP 80.00", "sub") + Street.Line("Delivery", "EGP 20.00", "sub") +
              Street.Line("Voucher WELCOME50", "−EGP 50.00") + Street.Line("Total", "EGP 190.00", "total") + "</dl>")}</div></div>
          <div class='how-copy'>
            <h2 id='how-title'>Lunch and medicine, one checkout</h2>
            <p>Fill one cart from any shop in your zone. Dawra splits it by shop, and each part gets its own rider, so lunch never waits for the pharmacy.</p>
            <p>Vouchers come off the whole order. Pay by cash, saved card or wallet, and cancel for a refund any time before pickup.</p>
          </div>
        </section>
        """;

    private static readonly (string Role, string Arabic, string Text)[] Others =
    [
        ("Partner", "شريك", "List your shop, run your catalog, and see what’s selling."),
        ("Rider", "مندوب", "Go available, work through your deliveries, and track your earnings."),
        ("Admin", "مشرف", "Approve shops, manage zones and vouchers, and watch the platform.")
    ];

    public static IResult Page(HttpContext context, Html html)
    {
        if (context.User.Identity?.IsAuthenticated == true) return Results.Redirect("/home");
        var others = string.Concat(Others.Select(o => $"<li><h3 class='sign'>{o.Role}<span lang='ar' dir='rtl'>{o.Arabic}</span></h3><p>{o.Text}</p><div class='actions'>" +
            Link($"/login/{o.Role.ToLowerInvariant()}", "Log in") + (o.Role == "Admin" ? "" : Link($"/register/{o.Role.ToLowerInvariant()}", "Register", "text-link")) + "</div></li>"));
        return html.Page(context, "Local delivery marketplace", Hero + Split + $"""
            <section class='roles' id='roles' aria-labelledby='roles-title'>
              <h2 id='roles-title'>Who are you on this round?</h2>
              <div class='roles-grid'>
                <article class='role-main'><div class='role-art'>{Street.Goods("pizza", "")}{Street.Goods("ice cream", "")}{Street.Goods("vitamin", "")}{Street.Goods("sandwich", "")}</div><h3>Customer<span lang='ar' dir='rtl'>عميل</span></h3><p>Shop your street and follow every rider to the door.</p>
                  <div class='actions'><a class='button taxi' href='/login/customer'>Log in</a><a class='text-link' href='/register/customer'>Register</a></div></article>
                <ul class='role-list'>{others}</ul>
              </div>
            </section>
            """);
    }
}
