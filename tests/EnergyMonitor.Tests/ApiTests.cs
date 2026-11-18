using System.Net;
using System.Net.Http.Json;
using EnergyMonitor.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace EnergyMonitor.Tests;

public class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"hem-test-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Default", $"Data Source={_db}");
        builder.UseSetting("Collector:Enabled", "false");
        builder.UseSetting("Energy:SimulatorBackfillDays", "20");
    }

    public async Task<HttpClient> CreateUserAndClient(string user = "tester", string password = "una-password-lunga")
    {
        using (var scope = Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            if (await users.FindByNameAsync(user) is null)
                Assert.True((await users.CreateAsync(new IdentityUser(user), password)).Succeeded);
        }
        var c = CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        c.DefaultRequestHeaders.Add("X-Requested-With", "hem");
        return c;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_db);
    }
}

public class ApiTests(ApiFactory f) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData("/api/live")]
    [InlineData("/api/series?from=2026-01-01&to=2026-01-31&res=day")]
    [InlineData("/api/summary?from=2026-01-01&to=2026-01-31")]
    [InlineData("/api/auth/me")]
    public async Task ProtectedEndpoints_Return401WithoutLogin(string url)
    {
        var res = await f.CreateClient().GetAsync(url);
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Login_WithoutCsrfHeader_IsRejected()
    {
        await f.CreateUserAndClient();
        var res = await f.CreateClient().PostAsJsonAsync("/api/auth/login", new { username = "tester", password = "una-password-lunga" });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Login_SetsSecureCookie_AndGrantsAccess()
    {
        var c = await f.CreateUserAndClient();
        var res = await c.PostAsJsonAsync("/api/auth/login", new { username = "tester", password = "una-password-lunga", rememberMe = false });
        res.EnsureSuccessStatusCode();
        var cookie = Assert.Single(res.Headers.GetValues("Set-Cookie"), h => h.StartsWith("hem.auth="));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);

        var today = DateOnly.FromDateTime(DateTime.Today);
        var series = await c.GetFromJsonAsync<List<SeriesPointDto>>($"/api/series?from={today.AddDays(-10):yyyy-MM-dd}&to={today:yyyy-MM-dd}&res=day");
        Assert.NotNull(series);
        Assert.True(series.Count >= 10);
        Assert.All(series, p => Assert.True(p.LoadWh > 0));

        Assert.Equal(HttpStatusCode.BadRequest, (await c.GetAsync("/api/series?from=2026-01-01&to=2026-12-31&res=minute")).StatusCode);
    }

    [Fact]
    public async Task WrongPassword_LocksAccountAfterFiveAttempts()
    {
        var c = await f.CreateUserAndClient("lockme", "password-corretta-1");
        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await c.PostAsJsonAsync("/api/auth/login", new { username = "lockme", password = "sbagliata" })).StatusCode);
        var res = await c.PostAsJsonAsync("/api/auth/login", new { username = "lockme", password = "password-corretta-1" });
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        Assert.Contains("locked", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task SecurityHeaders_ArePresent()
    {
        var res = await f.CreateClient().GetAsync("/healthz");
        Assert.True(res.Headers.Contains("Content-Security-Policy"));
        Assert.Equal("DENY", res.Headers.GetValues("X-Frame-Options").Single());
    }

    private record SeriesPointDto(DateTime Start, string Label, double LoadWh, double PvWh);
}
