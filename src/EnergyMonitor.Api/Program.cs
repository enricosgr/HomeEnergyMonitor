using System.Threading.RateLimiting;
using EnergyMonitor.Api;
using EnergyMonitor.Api.Data;
using EnergyMonitor.Api.Endpoints;
using EnergyMonitor.Api.Hubs;
using EnergyMonitor.Api.Services;
using EnergyMonitor.Api.Sources;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var cfg = builder.Configuration;

// ---------- Options ----------
var energy = cfg.GetSection(EnergyOptions.Section).Get<EnergyOptions>() ?? new EnergyOptions();
var tz = TimeZoneInfo.FindSystemTimeZoneById(energy.TimeZone);
builder.Services.AddSingleton(energy);
builder.Services.AddSingleton(tz);

// ---------- Database ----------
var provider = cfg["Database:Provider"] ?? "sqlite";
var conn = cfg.GetConnectionString("Default") ?? "Data Source=energy.db";
builder.Services.AddDbContext<AppDbContext>(o =>
{
    if (provider.Equals("postgres", StringComparison.OrdinalIgnoreCase)) o.UseNpgsql(conn);
    else o.UseSqlite(conn);
});

// ---------- Identity / auth ----------
builder.Services.AddIdentity<IdentityUser, IdentityRole>(o =>
    {
        o.Password.RequiredLength = 12;
        o.Password.RequireNonAlphanumeric = false;
        o.Password.RequireUppercase = false;
        o.Password.RequireDigit = false; // NIST 800-63B: length over composition rules
        o.Lockout.MaxFailedAccessAttempts = 5;
        o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        o.Lockout.AllowedForNewUsers = true;
        o.User.RequireUniqueEmail = false;
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders();

var requireHttps = cfg.GetValue("Security:RequireHttps", !builder.Environment.IsDevelopment());
builder.Services.ConfigureApplicationCookie(o =>
{
    o.Cookie.Name = "hem.auth";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Strict;
    o.Cookie.SecurePolicy = requireHttps ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
    o.ExpireTimeSpan = TimeSpan.FromDays(14);
    o.SlidingExpiration = true;
    // API: answer 401/403 instead of redirecting to a login page.
    o.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = 401; return Task.CompletedTask; };
    o.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = 403; return Task.CompletedTask; };
});
// Re-validate the security stamp often so a password change logs out other sessions quickly.
builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(5));

var keysPath = cfg["DataProtection:KeysPath"];
if (!string.IsNullOrEmpty(keysPath))
    builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(keysPath)).SetApplicationName("HomeEnergyMonitor");

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    o.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(5) }));
});

builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    // Behind Cloudflare Tunnel / reverse proxy on the same host or docker network.
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
    foreach (var net in new[] { "127.0.0.0/8", "10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16" })
        o.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(net));
});

// ---------- Data collection ----------
builder.Services.AddSingleton<LiveState>();
builder.Services.AddHttpClient();
builder.Services.AddSingleton<IMeterSource>(sp => energy.Source.ToLowerInvariant() switch
{
    "modbus" => new ModbusMeterSource(energy.Modbus, sp.GetRequiredService<ILogger<ModbusMeterSource>>()),
    "shelly" => new ShellySource(sp.GetRequiredService<IHttpClientFactory>().CreateClient(), energy.Shelly),
    _ => new SimulatorSource(energy, tz),
});
if (cfg.GetValue("Collector:Enabled", true)) builder.Services.AddHostedService<CollectorService>();

builder.Services.AddSignalR();

var app = builder.Build();

// ---------- Database init + CLI ----------
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.EnsureCreatedAsync();

    if (args.Length > 0 && args[0] == "user")
    {
        Environment.Exit(await UserCli.RunAsync(args[1..], scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>()));
    }

    // Remove all stored energy data (e.g. the simulated history) before switching to a real meter. Users are kept.
    if (args is ["data", "clear"])
    {
        var deleted = await db.Buckets.ExecuteDeleteAsync();
        Console.WriteLine($"Deleted {deleted} energy records. Restart the app to reset the live totals.");
        Environment.Exit(0);
    }

    if (energy.Source == "simulator")
        await SimulatorBackfill.RunAsync(db, energy, tz, app.Logger);
}

// ---------- Pipeline ----------
app.UseForwardedHeaders();
if (requireHttps) app.UseHsts();

app.Use(async (ctx, next) =>
{
    var h = ctx.Response.Headers;
    h["X-Content-Type-Options"] = "nosniff";
    h["X-Frame-Options"] = "DENY";
    h["Referrer-Policy"] = "no-referrer";
    h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    h["Content-Security-Policy"] =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'self'";

    // CSRF defence in depth (on top of SameSite=Strict): state-changing API calls must carry a custom header,
    // which browsers do not allow cross-site forms to send.
    if (ctx.Request.Path.StartsWithSegments("/api") && !HttpMethods.IsGet(ctx.Request.Method) && !HttpMethods.IsHead(ctx.Request.Method)
        && ctx.Request.Headers["X-Requested-With"] != "hem")
    {
        ctx.Response.StatusCode = 400;
        return;
    }
    await next();
});

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapAuthEndpoints();
app.MapDataEndpoints();
app.MapHub<LiveHub>("/hubs/live");
app.MapGet("/healthz", () => Results.Ok("ok"));
app.MapFallbackToFile("index.html");

app.Run();

public partial class Program;
