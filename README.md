# Dawra

A local delivery marketplace for neighbourhood restaurants and pharmacies, built on SQL Server. Customers order from several shops in one checkout and follow each delivery to the door. Partners run their business and catalog, riders work through their deliveries, and admins approve businesses and watch the platform.

Most of the business logic lives in the database: about 40 stored procedures and 40 functions and views handle sign-up, checkout, rider assignment, refunds, vouchers and reporting. A small ASP.NET Core site sits on top of them and renders the pages on the server.

Built by a team of five as the Databases I course project at the German University in Cairo (Winter 2026).

**Live demo:** none. It needs SQL Server, so it runs locally (see [Run it locally](#run-it-locally)). Every page says that this is a portfolio project with made-up shops and orders.

The look comes from Cairo streets: enamel street signs in English and Arabic, painted shopfronts and paper receipts. *Dawra* (دورة) is Arabic for a round, the trip a rider makes from shop to door.

![Landing page](docs/screenshots/01-landing.png)

| Browse businesses | Order tracking |
| --- | --- |
| ![Customer browse](docs/screenshots/02-customer-browse.png) | ![Order tracking](docs/screenshots/05-customer-order-tracking.png) |
| **Cart and payment** | **Business page** |
| ![Cart](docs/screenshots/04-customer-cart.png) | ![Business page](docs/screenshots/03-customer-business.png) |
| **Partner: my business** | **Partner: sales reports** |
| ![Partner business](docs/screenshots/06-partner-business.png) | ![Partner reports](docs/screenshots/07-partner-reports.png) |
| **Rider: active deliveries** | **Admin: manage platform** |
| ![Rider deliveries](docs/screenshots/08-rider-deliveries.png) | ![Admin manage](docs/screenshots/09-admin-manage.png) |
| **Admin: platform reports** | **Mobile** |
| ![Admin reports](docs/screenshots/10-admin-reports.png) | ![Mobile order tracking](docs/screenshots/12-mobile-order-tracking.png) |

## Features

**Customers**
- Register, log in, keep several addresses and switch the active one (the active address sets the delivery zone).
- Search businesses by name or browse by product category, see ratings, open hours and the catalog.
- One cart across businesses. Checkout splits it into one sub-order per business, applies a voucher, and pays by cash, saved card or wallet.
- Track each sub-order (placed, rider assigned, picked up, delivered) with an estimated arrival time.
- Cancel before pickup with an automatic refund, reorder a past order, rate the business and the rider, keep favourites.

**Partners**
- Register a restaurant or pharmacy (it waits for admin approval), edit its details and phones.
- Add and edit products, toggle availability, set promotions.
- Sales and feedback reports for any date range.

**Riders**
- Go available or unavailable, see active deliveries, mark them picked up and delivered.
- Earnings, rating summary and delivery history.

**Motion that explains the product**
- The front page map shows one order leaving two shops with two riders and arriving at one door. It can be paused, and it stops when it is off screen.
- Open shops roll their shutter up; closed ones keep it down. A clicked shopfront grows into the shop's page.
- On the order page the rider drives along the road to the step the delivery has reached.
- With "reduce motion" turned on, everything is still.

**Admins**
- Approve, reject, suspend and reinstate businesses; blacklist customers; issue vouchers.
- Super admins create admins, zones and delivery fees; zone admins only manage their own zone.
- Platform reports: zone comparison, daily revenue and commission, top riders, top-selling products, business ratings, and a health snapshot.

## Tech stack

| Layer | Tools |
| --- | --- |
| Database | Microsoft SQL Server 2022, T-SQL: 25 tables, 41 stored procedures, 38 functions, 14 views |
| Web | ASP.NET Core on .NET 10 (minimal APIs, server-rendered HTML, plain CSS and JavaScript, no framework), Microsoft.Data.SqlClient |
| Security | Cookie authentication with roles, antiforgery tokens on every POST, rate-limited login and sign-up, Content-Security-Policy, parameterised SQL only |
| Local setup | Docker (SQL Server container) on macOS/Linux, `sqlcmd` on Windows |

## Architecture

```
Browser ──HTML forms──▶ ASP.NET Core (Program.cs + one file per area)
                            │  parameterised queries / EXEC stored procedure
                            ▼
                      SQL Server: DawraMarketplace
                      tables · procedures (writes) · functions and views (reads)
```

Every write goes through a stored procedure that returns `0` or a negative error code, and the site turns the code into a friendly message. Reads use table-valued functions and views. Details, data model and key decisions are in [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

## Run it locally

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and SQL Server.

### macOS or Linux (Docker)

```bash
git clone https://github.com/youssefabotaleb20/dawra-marketplace.git
cd dawra-marketplace
./run-mac.sh            # starts SQL Server in Docker, builds and seeds the database, opens http://localhost:5089
./run-mac.sh --reset    # drops and rebuilds the database
```

The script makes a random `sa` password on first run and keeps it in `.sa-password` (git-ignored). Set `DAWRA_SA_PASSWORD` to use your own.

### Windows (SQL Server Express or LocalDB)

```bat
setup-windows.cmd                          :: localhost\SQLEXPRESS
setup-windows.cmd "(localdb)\MSSQLLocalDB" :: or LocalDB
dotnet run
```

If you are not on SQL Server Express, set the connection string (next section).

### Database scripts

Run them in order on a fresh server:

1. `database/01_schema.sql`: creates the `DawraMarketplace` database, all tables, procedures, functions and views.
2. `database/02_seed_data.sql`: sample zones, users, businesses, products, orders and deliveries.
3. `database/03_web_helpers.sql`: read helpers the pages use (profiles, cart lines, order tracking).

### Demo logins (seed data)

| Role | Username | Password |
| --- | --- | --- |
| Admin (super) | `mona.hassan` | `Pass@001` |
| Partner | `tarek.fouad` | `Pass@004` |
| Rider | `ali.ibrahim` | `Pass@012` |
| Customer | `ahmed.salem` | `Pass@017` |

## Environment variables

| Name | Used by | Purpose |
| --- | --- | --- |
| `ConnectionStrings__Marketplace` | the web app | SQL Server connection string. Overrides `ConnectionStrings:Marketplace` in `appsettings.json` (default: `localhost\SQLEXPRESS`, Windows auth). |
| `DAWRA_SA_PASSWORD` | `run-mac.sh` | Optional `sa` password for the Docker SQL Server. |

## Deploy

Not deployed. It needs a SQL Server instance, which has no free always-on host that fits. To host it you would run SQL Server (Azure SQL, or a SQL Server container) and the site as a container or on Azure App Service, with `ConnectionStrings__Marketplace` set there.

## Project structure

```
Program.cs            app setup: auth, antiforgery, rate limits, security headers, error pages
Landing.cs            public front page with the animated map
Accounts.cs           login and registration for each role
Workspaces.cs         each role's home page
Shop.cs               browse, business page, cart, checkout, addresses, cards, favourites
CustomerOrders.cs     order list, order tracking with arrival estimates, cancel, reorder, feedback
PartnerManagement.cs  business profile and product catalog
AdminManagement.cs    approvals, suspensions, blacklist, vouchers, zones, admins
Reports.cs            partner, rider and admin reports
Database.cs           thin SqlClient wrapper (queries and stored procedure calls)
Html.cs               page layout, forms and tables
Street.cs             the drawn parts: signs, shopfronts, product drawings, delivery road, receipts
Flow.cs, Messages.cs  form helpers and error-code messages
wwwroot/assets/       style.css and app.js
wwwroot/images/       product drawings, icons and the map, all SVG
wwwroot/fonts/        Lalezar and Readex Pro (Open Font License), served from the site itself
database/             SQL scripts (schema, seed data, web helpers)
docs/                 architecture notes and screenshots
```

## Credits

Team project for Databases I at the German University in Cairo. The requirements, table design and procedure interfaces follow the course specification, and the sample data started from the course's seed file. The schema scripts, procedures, read helpers and website in this repo are the team's own work.
