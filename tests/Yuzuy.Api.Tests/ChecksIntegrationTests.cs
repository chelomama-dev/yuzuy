using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Yuzuy.Application.Checks;
using Yuzuy.Application.Monitors;
using Yuzuy.Infrastructure.Persistence;

namespace Yuzuy.Api.Tests;

[Collection(ApiTestCollection.Name)]
public sealed class ChecksIntegrationTests(YuzuyApiFixture fixture)
{
    [Theory]
    [InlineData("http://127.0.0.1/")]
    [InlineData("http://169.254.169.254/metadata/instance?api-version=2021-02-01")]
    [InlineData("https://10.1.2.3/")]
    [InlineData("http://[::1]/")]
    public async Task CheckNow_InternalTarget_IsBlockedBySsrfGuard(string url)
    {
        using var client = fixture.CreateClientForNewUser();
        var teamId = await client.CreateTeamAsync();
        var id = (await client.CreateMonitorAsync(teamId, ApiTestExtensions.MonitorBody(url: url))).Id("monitorId");

        var check = await client.PostAsync($"/api/teams/{teamId}/monitors/{id}/check-now", null, HttpStatusCode.OK);

        Assert.Equal("down", check.Id("status"));
        Assert.Equal(JsonValueKind.Null, check.GetProperty("httpStatusCode").ValueKind);
        Assert.Equal(JsonValueKind.Null, check.GetProperty("tcpMs").ValueKind);
        Assert.StartsWith("Blocked", check.Id("errorSummary"));
        Assert.Equal("down", (await client.GetAsync($"/api/teams/{teamId}/monitors/{id}", HttpStatusCode.OK)).Id("status"));
    }

    [Fact]
    public async Task CheckNow_PersistsTheResultAndUpdatesTheMonitor()
    {
        var runner = new FakeCheckRunner();
        await using var factory = WithRunner(runner);
        using var client = YuzuyApiFixture.CreateClientForUser(factory, "oid-check", "check@getyuzuy.com", "Check");
        var teamId = await client.CreateTeamAsync();
        var monitor = await client.CreateMonitorAsync(teamId, new
        {
            name = "M",
            url = "https://api.example.com/",
            httpMethod = "POST",
            headers = new Dictionary<string, string> { ["Authorization"] = "Bearer t" },
            body = "payload",
            timeoutMs = 4000,
            assertions = new object[]
            {
                new { type = "statusCode", @operator = "equals", expectedValue = "200", severity = "down" },
                new { type = "maxLatencyMs", @operator = "lessThanOrEqual", expectedValue = "100", severity = "degraded" }
            }
        });
        var url = $"/api/teams/{teamId}/monitors/{monitor.Id("monitorId")}";
        var expiresAt = DateTimeOffset.UtcNow.AddDays(45).AddHours(1);
        runner.Next = new CheckOutcome
        {
            HttpStatusCode = 200, DnsMs = 12, TcpMs = 18, TlsMs = 34, TtfbMs = 68, TotalMs = 142,
            SslExpiresAtUtc = expiresAt, SslIssuer = "CN=R11"
        };

        var check = await client.PostAsync($"{url}/check-now", null, HttpStatusCode.OK);

        // The engine got the decrypted secrets.
        Assert.Equal("Bearer t", runner.LastRequest!.Headers["Authorization"]);
        Assert.Equal("payload", runner.LastRequest.Body);
        Assert.Equal("POST", runner.LastRequest.HttpMethod);
        Assert.Equal(4000, runner.LastRequest.TimeoutMs);

        Assert.Equal(
            ["checkResultId", "monitorId", "executedAt", "status", "httpStatusCode", "dnsMs", "tcpMs", "tlsMs", "ttfbMs", "totalMs", "sslDaysRemaining", "errorSummary"],
            check.EnumerateObject().Select(p => p.Name));
        Assert.True(check.GetProperty("checkResultId").GetInt64() > 0);
        Assert.Equal("degraded", check.Id("status"));
        Assert.Equal(142, check.GetProperty("totalMs").GetInt32());
        Assert.Equal(45, check.GetProperty("sslDaysRemaining").GetInt32());
        Assert.Contains("maxLatencyMs", check.Id("errorSummary"));

        var detail = await client.GetAsync(url, HttpStatusCode.OK);
        Assert.Equal("degraded", detail.Id("status"));
        Assert.Equal(142, detail.GetProperty("lastTotalMs").GetInt32());
        Assert.Equal(45, detail.GetProperty("sslDaysRemaining").GetInt32());
        Assert.Equal("CN=R11", detail.Id("sslIssuer"));
        Assert.Equal(expiresAt, detail.GetProperty("sslExpiresAt").GetDateTimeOffset());
        Assert.Equal(check.GetProperty("executedAt").GetDateTimeOffset(), detail.GetProperty("lastCheckedAt").GetDateTimeOffset());
        Assert.Equal(100, detail.GetProperty("uptime24hPercent").GetDouble());

        // A connection failure flips the status but keeps the last known certificate.
        runner.Next = new CheckOutcome { Error = "The connection failed (ConnectionRefused).", TotalMs = 5 };
        await client.PostAsync($"{url}/check-now", null, HttpStatusCode.OK);
        detail = await client.GetAsync(url, HttpStatusCode.OK);
        Assert.Equal("down", detail.Id("status"));
        Assert.Equal("CN=R11", detail.Id("sslIssuer"));
        Assert.Equal(50, detail.GetProperty("uptime24hPercent").GetDouble());
        var listed = (await client.GetAsync($"/api/teams/{teamId}/monitors", HttpStatusCode.OK)).GetProperty("monitors")[0];
        Assert.Equal(50, listed.GetProperty("uptime24hPercent").GetDouble());

        // Pausing and resuming restores the last known status.
        await client.PatchAsync(url, new { isPaused = true }, HttpStatusCode.OK);
        Assert.Equal("down", (await client.PatchAsync(url, new { isPaused = false }, HttpStatusCode.OK)).Id("status"));

        // Another host means another certificate.
        var moved = await client.PatchAsync(url, new { url = "https://other.example.com/" }, HttpStatusCode.OK);
        Assert.Equal(JsonValueKind.Null, moved.GetProperty("sslIssuer").ValueKind);
    }

    [Fact]
    public async Task Checks_AreListedNewestFirstWithLimit()
    {
        var runner = new FakeCheckRunner();
        await using var factory = WithRunner(runner);
        using var client = YuzuyApiFixture.CreateClientForUser(factory, "oid-checks", "checks@getyuzuy.com", "Checks");
        var teamId = await client.CreateTeamAsync();
        var url = $"/api/teams/{teamId}/monitors/{(await client.CreateMonitorAsync(teamId)).Id("monitorId")}";
        for (var i = 1; i <= 3; i++)
        {
            runner.Next = new CheckOutcome { HttpStatusCode = 200, TotalMs = i };
            await client.PostAsync($"{url}/check-now", null, HttpStatusCode.OK);
        }

        async Task<List<int>> TotalsAsync(string query = "") =>
            (await client.GetAsync($"{url}/checks{query}", HttpStatusCode.OK)).GetProperty("checks").EnumerateArray()
                .Select(c => c.GetProperty("totalMs").GetInt32()).ToList();

        Assert.Equal([3, 2, 1], await TotalsAsync());
        Assert.Equal([3, 2], await TotalsAsync("?limit=2"));
        Assert.Equal([3, 2, 1], await TotalsAsync("?limit=200"));
        foreach (var limit in new[] { "0", "201", "-1", "abc" })
        {
            await client.GetAsync($"{url}/checks?limit={limit}", HttpStatusCode.BadRequest);
        }
    }

    [Fact]
    public async Task CheckNow_AllowsTenPerUserPerDayAcrossTeams()
    {
        var runner = new FakeCheckRunner();
        await using var factory = WithRunner(runner);
        using var client = YuzuyApiFixture.CreateClientForUser(factory, "oid-quota", "quota@getyuzuy.com", "Quota");
        var teamId = await client.CreateTeamAsync();
        var url = $"/api/teams/{teamId}/monitors/{(await client.CreateMonitorAsync(teamId)).Id("monitorId")}";

        for (var i = 0; i < FreePlanLimits.MaxManualChecksPerUserPerDay - 1; i++)
        {
            await client.PostAsync($"{url}/check-now", null, HttpStatusCode.OK);
        }

        // A monitor that doesn't exist doesn't use up the allowance.
        await client.PostAsync($"/api/teams/{teamId}/monitors/{Guid.NewGuid()}/check-now", null, HttpStatusCode.NotFound);
        await client.PostAsync($"{url}/check-now", null, HttpStatusCode.OK);

        var problem = await client.PostAsync($"{url}/check-now", null, HttpStatusCode.TooManyRequests);
        Assert.Equal(
            "Has alcanzado el límite de 10 comprobaciones manuales al día. Se renueva a las 00:00 UTC.",
            problem.Id("detail"));
        Assert.Equal(FreePlanLimits.MaxManualChecksPerUserPerDay, runner.Urls.Count);

        // Per user: a new team doesn't reset it, another user has their own.
        var otherTeam = await client.CreateTeamAsync();
        var otherUrl = $"/api/teams/{otherTeam}/monitors/{(await client.CreateMonitorAsync(otherTeam)).Id("monitorId")}";
        await client.PostAsync($"{otherUrl}/check-now", null, HttpStatusCode.TooManyRequests);
        using var someoneElse = YuzuyApiFixture.CreateClientForUser(factory, "oid-quota-2", "quota2@getyuzuy.com", "Quota 2");
        var theirTeam = await someoneElse.CreateTeamAsync();
        var theirUrl = $"/api/teams/{theirTeam}/monitors/{(await someoneElse.CreateMonitorAsync(theirTeam)).Id("monitorId")}";
        await someoneElse.PostAsync($"{theirUrl}/check-now", null, HttpStatusCode.OK);

        // It renews on the next UTC day.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<YuzuyDbContext>();
            var yesterday = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);
            await db.Users.Where(u => u.EntraOid == "oid-quota")
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.ManualChecksDayUtc, yesterday));
        }

        await client.PostAsync($"{url}/check-now", null, HttpStatusCode.OK);
    }

    [Fact]
    public async Task CheckNow_ParallelRequestsCannotGoPastTheAllowance()
    {
        await using var factory = WithRunner(new FakeCheckRunner());
        using var client = YuzuyApiFixture.CreateClientForUser(factory, "oid-burst", "burst@getyuzuy.com", "Burst");
        var teamId = await client.CreateTeamAsync();
        var url = $"/api/teams/{teamId}/monitors/{(await client.CreateMonitorAsync(teamId)).Id("monitorId")}/check-now";

        var responses = await Task.WhenAll(Enumerable.Range(0, 25).Select(_ => client.PostAsync(url, null)));

        Assert.Equal(
            FreePlanLimits.MaxManualChecksPerUserPerDay,
            responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.All(
            responses.Where(r => r.StatusCode != HttpStatusCode.OK),
            r => Assert.Equal(HttpStatusCode.TooManyRequests, r.StatusCode));
    }

    private WebApplicationFactory<Program> WithRunner(FakeCheckRunner runner) =>
        fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<ICheckRunner>(runner)));
}
