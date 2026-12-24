using static Marketplace.Database;
using static Marketplace.Flow;
using static Marketplace.Html;

namespace Marketplace;

internal static class Reports
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/partner/reports", Partner).RequireAuthorization(p => p.RequireRole("Partner"));
        app.MapGet("/rider/reports", Rider).RequireAuthorization(p => p.RequireRole("Rider"));
        app.MapGet("/admin/reports", Admin).RequireAuthorization(p => p.RequireRole("Admin"));
    }

    private sealed record Period(DateOnly From, DateOnly To, DateOnly Day)
    {
        public static Period? Read(HttpContext c)
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            var q = c.Request.Query;
            if (!IsoDate(q.ContainsKey("from") ? q["from"].ToString() : today.AddDays(-29).ToString("yyyy-MM-dd"), out var from) ||
                !IsoDate(q.ContainsKey("to") ? q["to"].ToString() : today.ToString("yyyy-MM-dd"), out var to) || from > to ||
                !IsoDate(q.ContainsKey("day") ? q["day"].ToString() : today.ToString("yyyy-MM-dd"), out var day)) return null;
            return new(from, to, day);
        }

        public string Filter(bool daily = false) => "<form method='get' class='panel filter'>" +
            Input("From", "from", type: "date", extra: Value(From.ToString("yyyy-MM-dd"))) +
            Input("Through", "to", type: "date", extra: Value(To.ToString("yyyy-MM-dd"))) +
            (daily ? Input("Revenue day", "day", type: "date", extra: Value(Day.ToString("yyyy-MM-dd"))) : "") +
            "<button type='submit'>Update reports</button></form>";
    }

    private static IResult Invalid(HttpContext c, Html html) => html.Page(c, "Invalid dates",
        Heading("Those dates don’t work", "") + Notice("Choose valid dates with the start on or before the end.") + Link(c.Request.Path.ToString(), "Reset dates"), 400);

    private static string Ratings(string title, Row? row, string count)
    {
        if (row is null || row.Number(count) == 0) return Panel(title, "<p class='muted'>No ratings yet.</p>");
        (string Key, string Label)[] stars = [("five_star", "5 stars"), ("four_star", "4 stars"), ("three_star", "3 stars"), ("two_star", "2 stars"), ("one_star", "1 star")];
        decimal max = stars.Max(s => Number(row, s.Key));
        return Panel(title, $"<div class='ratings'><p><strong>{Encode(Format(row.GetValueOrDefault("avg_rating")))}</strong> out of 5, from {row.Number(count)} {(row.Number(count) == 1 ? "rating" : "ratings")}</p><dl>" +
            string.Concat(stars.Select(s => $"<div><dt>{s.Label}</dt><dd>{Street.Bar(Number(row, s.Key), max)}<span>{row.Number(s.Key)}</span></dd></div>")) + "</dl></div>");
    }

    private static async Task<IResult> Partner(HttpContext c, Html html, Database db)
    {
        if (!db.IsConfigured) return Unavailable(c, html);
        if (Period.Read(c) is not { } period) return Invalid(c, html);
        var ct = c.RequestAborted;
        var business = (await db.QueryAsync("SELECT * FROM dbo.h_MyBusiness(@id)", ct, Int("@id", UserId(c)))).SingleOrDefault();
        if (business is null) return html.Page(c, "Business performance", Notice("Register a business to see its performance.") + Link("/partner/manage", "Register business"));
        int id = business.Number("business_id");
        var sales = await db.QueryAsync("SELECT * FROM dbo.BusinessSalesReport(@id, @from, @to) ORDER BY revenue_per_product DESC, product_name",
            ct, Int("@id", id), Date("@from", period.From), Date("@to", period.To));
        var ratings = await db.QueryAsync("SELECT * FROM dbo.BusinessFeedbackOverview(@id)", ct, Int("@id", id));
        return html.Page(c, "Business performance", Heading("Sales and feedback", business.Text("business_name"), business.Text("zone_name")) + period.Filter() +
            Table("Product sales", sales, "revenue_per_product", ("product_name", "Product"), ("units_sold", "Units sold"), ("revenue_per_product", "Revenue (EGP)")) +
            Ratings("Customer feedback, all time", ratings.SingleOrDefault(), "number_of_feedbacks"));
    }

    private static async Task<IResult> Rider(HttpContext c, Html html, Database db)
    {
        if (!db.IsConfigured) return Unavailable(c, html);
        if (Period.Read(c) is not { } period) return Invalid(c, html);
        var ct = c.RequestAborted;
        int id = UserId(c);
        var earnings = await db.QueryAsync("SELECT * FROM dbo.My_Earnings(@id, @from, @to)", ct, Int("@id", id), Date("@from", period.From), Date("@to", period.To));
        var ratings = await db.QueryAsync("SELECT * FROM dbo.My_Rating_Summary(@id)", ct, Int("@id", id));
        var history = await db.QueryAsync("SELECT * FROM dbo.My_Delivery_History(@id, @from, @to) ORDER BY assigned_at DESC",
            ct, Int("@id", id), Date("@from", period.From), Date("@to", period.To));
        var times = history.Where(r => r.GetValueOrDefault("tracking_time") is not null).Select(r => r.Number("tracking_time")).ToList();
        return html.Page(c, "My performance", Heading("My earnings and ratings", "") + period.Filter() +
            (times.Count > 0 ? Workspaces.Metric("Average tracked minutes", times.Average().ToString("0.0")) : "") +
            Table("Delivery earnings", earnings, ("completed_deliveries", "Completed"), ("total_delivery_fees", "Delivery fees (EGP)"),
                ("total_earnings", "Your earnings (EGP)")) + Ratings("Customer ratings, all time", ratings.SingleOrDefault(), "ratings_count") +
            Table("Delivery history", history, ("order_id", "Order"), ("business_name", "Business"), ("status", "Status"),
                ("assigned_at", "Assigned"), ("picked_up_at", "Picked up"), ("delivered_at", "Delivered"), ("tracking_time", "Minutes")));
    }

    private static async Task<IResult> Admin(HttpContext c, Html html, Database db)
    {
        if (!db.IsConfigured) return Unavailable(c, html);
        if (Period.Read(c) is not { } period) return Invalid(c, html);
        var ct = c.RequestAborted;
        var zones = await db.QueryAsync("""
            SELECT b.zone_name, b.business_count, o.number_of_orders, o.avg_order_total, o.platform_commission,
                   d.delivery_count, d.avg_tracking_time
            FROM dbo.BusinessesPerZone b JOIN dbo.ZoneDeliveryPerformance d ON d.zone_id = b.zone_id
            CROSS APPLY dbo.ZoneOrderReport(b.zone_id, @from, @to) o
            ORDER BY o.number_of_orders DESC, b.zone_name;
            """, ct, Date("@from", period.From), Date("@to", period.To));
        var revenue = await db.QueryAsync("SELECT * FROM dbo.Daily_Revenue_Report(@day) ORDER BY zone_name, business_type", ct, Date("@day", period.Day));
        var topRiders = await db.QueryAsync("SELECT * FROM dbo.TopRiders(@from, @to) ORDER BY rider_rank", ct, Date("@from", period.From), Date("@to", period.To));
        var riders = await db.QueryAsync("SELECT * FROM dbo.RiderPerformanceSummary ORDER BY completed_deliveries, avg_rating, rider_name", ct);
        var products = await db.QueryAsync("SELECT * FROM dbo.TopSellingProducts ORDER BY units_sold DESC, product_id", ct);
        var ratings = await db.QueryAsync("SELECT * FROM dbo.BusinessRatingsSummary ORDER BY CASE WHEN avg_rating IS NULL THEN 1 ELSE 0 END, avg_rating DESC, business_name", ct);
        return html.Page(c, "Platform reports", Heading("Platform reports", "") + period.Filter(true) +
            Table("Zones in this period", zones, "platform_commission", ("zone_name", "Zone"), ("business_count", "Active businesses"),
                ("number_of_orders", "Orders"), ("avg_order_total", "Average order (EGP)"), ("platform_commission", "Commission (EGP)"),
                ("delivery_count", "Deliveries (all time)"), ("avg_tracking_time", "Avg. minutes (all time)")) +
            Workspaces.Metric("Commission for selected day", EGP(revenue.Sum(r => Number(r, "platform_commission")))) +
            Table("Daily revenue", revenue, "gross_sales", ("zone_name", "Zone"), ("business_type", "Type"), ("number_of_suborders", "Order parts"),
                ("gross_sales", "Gross sales (EGP)"), ("delivery_fees", "Delivery fees (EGP)"), ("platform_commission", "Commission (EGP)")) +
            Table("Top riders in this period", topRiders, "completed_delivery_count", ("rider_rank", "Rank"), ("rider_name", "Rider"), ("completed_delivery_count", "Completed")) +
            Table("All riders, all time", riders, ("rider_name", "Rider"), ("zone_name", "Zone"), ("completed_deliveries", "Completed"), ("avg_rating", "Average rating")) +
            Table("Best-selling products, all time", products, "units_sold", ("product_name", "Product"), ("business_name", "Business"), ("business_type", "Type"),
                ("units_sold", "Units sold"), ("total_revenue", "Revenue (EGP)")) +
            Table("Business ratings", ratings, ("business_name", "Business"), ("avg_rating", "Average rating"), ("ratings_count", "Ratings")));
    }
}
