# Dawra architecture

## The pieces

| Piece | Where | What it does |
| --- | --- | --- |
| SQL Server database `DawraMarketplace` | `database/01_schema.sql` | 25 tables plus the business logic: stored procedures for every write, functions and views for reports. |
| Sample data | `database/02_seed_data.sql` | 4 zones, 24 users across all roles, 8 businesses, products, carts, orders, deliveries and feedback. |
| Read helpers | `database/03_web_helpers.sql` | Small views and functions that shape rows for the pages: profiles, lists, cart lines, order tracking. |
| Website | `*.cs` (ASP.NET Core, .NET 10) | Server-rendered HTML pages for the four roles. No client framework. |
| Look and motion | `Street.cs`, `Landing.cs`, `wwwroot/` | The drawn components, one stylesheet, one script, SVG drawings and self-hosted fonts. |
| Local runners | `run-mac.sh`, `setup-windows.cmd` | Build and seed the database, then start the site on `http://localhost:5089`. |

There is no separate API layer or ORM. The site talks to SQL Server directly through `Database.cs`, a thin wrapper over `Microsoft.Data.SqlClient`.

## A request, end to end

Take a customer placing an order:

1. The cart page (`Shop.cs`) reads the cart with `h_CartItems`, the saved cards with `h_MyCards` and unused vouchers with `h_MyVouchers`.
2. The customer picks a payment method and a voucher, then posts the form. The antiforgery middleware in `Program.cs` checks the token on every POST.
3. The review step calls `Calculate_Voucher_Discount` and shows the totals.
4. "Place order" posts to `/shop/checkout/place`, which runs `EXEC dbo.Checkout_Cart` with typed parameters.
5. Inside one transaction, `Checkout_Cart`:
   - locks the cart, products and businesses, and checks that everything is still available and the business is open now;
   - creates the order and one sub-order per business, with that zone's delivery fee;
   - takes payment (wallet balance, card or cash) and marks the voucher used;
   - assigns each sub-order to the least busy available rider in the zone, locking the zone's riders so two checkouts can't race for the same rider;
   - returns `0`, or a negative code such as `-4` when an item became unavailable.
6. The site redirects to `/shop/orders?result=placed`, or back with the error code, which `Messages.cs` turns into a plain sentence.

The rider then sees the delivery on their workspace (`My_Active_Deliveries`) and moves it along with `Mark_Picked_Up` and `Mark_Delivered`. Each step updates the sub-order and recalculates the parent order's status (`helper_Refresh_Order`).

## Data model

```
Users ─┬─ Admin (role, zone)          Zone ── delivery_fee
       ├─ Partner ── Business ─┬─ Restaurant / Pharmacy
       │                       ├─ Business_Phone
       │                       └─ Product
       ├─ Rider (zone, vehicle, availability)
       └─ Customer ─┬─ Address (zone, is_active)
                    ├─ Card
                    ├─ Cart ── CartItem ── Product
                    ├─ Voucher
                    ├─ Favorite_Business / Favorite_Product
                    └─ Orders ── SubOrder (one per business) ─┬─ Delivery (rider, timestamps, rider_rating)
                                    └─ Payment                └─ Feedback (business rating)
Blacklist (customer, admin, reason)
```

- `Users` holds the shared account fields; each role table uses the same id (specialisation).
- An order belongs to the customer's active address, so its zone, and is split into sub-orders by business. A sub-order moves through Placed, Assigned, Picked Up, Delivered or Cancelled. The order's own status follows from its sub-orders.

## Security model

- **Authentication:** cookie auth (`HttpOnly`, `SameSite=Lax`, 4-hour expiry). Each role has its own login; the role is a claim, and every page checks it. A user who opens another role's page gets `/denied`.
- **Authorization in the data:** pages only ask for the signed-in user's own rows (for example `h_MyBusiness(@partner_id)` with the id from the cookie), so changing an id in the URL shows "not found". Zone admins are limited to their zone by `helper_Admin_Scope` inside the procedures.
- **CSRF:** antiforgery token on every form and checked on every POST.
- **Brute force:** login and registration are rate-limited to 12 attempts a minute per IP.
- **Injection:** all SQL is parameterised; user input never goes into SQL text.
- **Headers:** `Content-Security-Policy` (self only, no framing), `X-Content-Type-Options: nosniff`, `Cache-Control: no-store`.
- **Card data:** only the last four digits leave the database (`h_MyCards`).

## Key decisions

- **Business rules in stored procedures.** The course is about databases, and keeping validation, money movement and rider assignment in T-SQL means one transaction guards each action, whatever client calls it. The website stays thin and cannot skip a rule.
- **Return codes instead of exceptions.** Every procedure catches its own errors, rolls back (or back to a savepoint when called inside another transaction) and returns `0` or a negative code. The site maps codes to messages per action, so users see a plain sentence instead of a SQL error.
- **Locking hints on checkout.** `UPDLOCK, HOLDLOCK` on the rows a checkout reads stops two customers buying the last item, or two orders taking the same rider, at the same moment.
- **Server-rendered HTML, no framework.** Forms and full page loads are enough for this app, load fast, and keep the work on the database. It also means there is no API surface to secure separately.
- **Drawings chosen by product name.** The database has no product pictures, so `Street.Goods` matches words in the product's name and category ("pizza", "vitamin") to an SVG drawing and falls back to a shopping bag. Partners get artwork for new products without uploads or storage.
- **Pages work without JavaScript.** `app.js` only adds to finished HTML: quantity buttons, a styled "are you sure?" dialog, fields that show only when they matter, and the motion. If it fails to load, only the confirmation step and the map animation are lost.
- **No inline styles.** The Content-Security-Policy blocks them, so report bars use SVG attributes and states use `data-` attributes that the stylesheet reads.
- **Caching.** Pages are `no-store` because they hold personal data. Fonts are cached for a year, and the other static files are checked for changes on each use.
- **Arrival estimates from real data.** The order page uses the longer of the business's promised time and the zone's measured pickup-to-door average (`ZoneDeliveryPerformance`), and ignores averages that are far off the promise so one very late delivery can't skew it. Three hours past the estimate, the page says the delivery is overdue instead of "any minute".
- **Docker for macOS.** SQL Server has no native macOS build, so `run-mac.sh` runs the official container and generates a local `sa` password instead of keeping one in the repo.

## Known limits

- `Update_Business_Info` needs a new phone number on every call, so a partner cannot change opening hours without adding one. The form asks for it up front. Making `@phone` optional would be a change to the course's procedure interface.
- The sample orders are from September 2026, so reports for the last 30 days are empty until you pick those dates or place new orders.
- Passwords are stored and compared in plain text, because the course schema fixes `Users.password` as `varchar(30)`. A real deployment would store a salted hash (for example PBKDF2) and compare in the app.
- No automated tests in this repo.
- Not deployed: it needs SQL Server, which has no free always-on host.
- Card payments are recorded, not charged; there is no payment provider.

## What I'd do next

- Hash passwords and add password reset.
- Add a tSQLt or xUnit + Testcontainers suite for the procedures.
- Live order tracking with SignalR instead of a page refresh.
- Containerise the site and deploy it with Azure SQL.
