using System.Threading.RateLimiting;
using Marketplace;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<Database>();
builder.Services.AddSingleton<Html>();
builder.Services.AddAntiforgery();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.Cookie.Name = "Marketplace.Session";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.LoginPath = "/";
    options.AccessDeniedPath = "/denied";
    options.ExpireTimeSpan = TimeSpan.FromHours(4);
});
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.OnRejected = async (context, _) =>
        await context.HttpContext.RequestServices.GetRequiredService<Html>().Page(context.HttpContext, "Too many attempts",
            Html.Heading("Too many attempts", "Wait a minute, then try again.") + Html.Link("/", "Back to start"), 429).ExecuteAsync(context.HttpContext);
    options.AddPolicy("account", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "local", _ => new FixedWindowRateLimiterOptions
        { PermitLimit = 12, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["Content-Security-Policy"] = "default-src 'self'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
    context.Response.Headers.CacheControl = "no-store";
    var html = context.RequestServices.GetRequiredService<Html>();
    try
    {
        await next(context);
    }
    catch (AntiforgeryValidationException) when (!context.Response.HasStarted)
    {
        await html.Page(context, "Form expired", Html.Heading("This form has expired", "Go back to your workspace and reopen the form.") +
            Html.Link("/", "Back to start"), 400).ExecuteAsync(context);
    }
    catch (SqlException ex) when (!context.Response.HasStarted)
    {
        app.Logger.LogWarning("SQL Server request failed with error number {Number}", ex.Number);
        await html.Page(context, "Database unavailable", Html.Heading("We couldn’t complete that action", "Check that SQL Server is running, then try again.") +
            Html.Link("/", "Back to start"), 503).ExecuteAsync(context);
    }
});
app.UseStatusCodePages(async status =>
{
    var context = status.HttpContext;
    if (context.Response.StatusCode != 404) return;
    var html = context.RequestServices.GetRequiredService<Html>();
    await html.Page(context, "Not found", Html.Heading("We couldn’t find that page",
        "It may belong to another account or no longer exist. Use the menu to go back to your workspace.") +
        Html.Link(context.User.Identity?.IsAuthenticated == true ? "/home" : "/", "Back to my workspace"), 404).ExecuteAsync(context);
});
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.Use(async (context, next) =>
{
    if (HttpMethods.IsPost(context.Request.Method))
        await context.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(context);
    await next(context);
});

// Pages are never cached, but fonts never change and the other files only need a quick "has it changed?" check.
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = file => file.Context.Response.Headers.CacheControl =
        file.File.Name.EndsWith(".woff2") ? "public, max-age=31536000, immutable" : "no-cache"
});
app.MapGet("/denied", (HttpContext context, Html html) => html.Page(context, "Access denied",
    Html.Heading("This page belongs to another role", "Return to your own workspace to continue.") +
    Html.Link("/home", "My workspace"), 403));
Accounts.Map(app);
Workspaces.Map(app);
Shop.Map(app);
PartnerManagement.Map(app);
Reports.Map(app);
AdminManagement.Map(app);
app.Run();
