using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Yuzuy.Application.Common;
using Yuzuy.Infrastructure;
using Yuzuy.Infrastructure.Persistence;

namespace Yuzuy.Api.Tests;

[Collection(ApiTestCollection.Name)]
public sealed class MonitorsIntegrationTests(YuzuyApiFixture fixture)
{
    private static readonly object FullBody = new
    {
        name = " API Pagos /health ",
        url = "https://api.example.com/health",
        httpMethod = "POST",
        headers = new Dictionary<string, string> { ["Authorization"] = "Bearer secret-token", ["X-Env"] = "header-value-2" },
        body = "{\"password\":\"body-secret\"}",
        intervalSeconds = 600,
        timeoutMs = 5000,
        assertions = new object[]
        {
            new { type = "statusCode", target = (string?)null, @operator = "equals", expectedValue = "200", severity = "down" },
            new { type = "jsonPath", target = "$.status", @operator = "exists", expectedValue = (string?)null, severity = "degraded" }
        }
    };

    [Fact]
    public async Task Create_ReturnsTheFullDetailShape()
    {
        using var client = fixture.CreateClientForNewUser();
        var teamId = await client.CreateTeamAsync();

        var created = await client.CreateMonitorAsync(teamId, FullBody);
        var detail = await client.GetAsync($"/api/teams/{teamId}/monitors/{created.Id("monitorId")}", HttpStatusCode.OK);

        Assert.Equal(created.GetRawText(), detail.GetRawText());
        Assert.Equal(
            ["monitorId", "projectId", "name", "url", "httpMethod", "headerNames", "hasBody", "intervalSeconds", "timeoutMs", "status",
             "isPaused", "lastCheckedAt", "lastTotalMs", "uptime24hPercent", "sslDaysRemaining", "sslIssuer", "sslExpiresAt", "assertions", "createdAt", "blockedInSpainBy"],
            detail.EnumerateObject().Select(p => p.Name));
        Assert.Equal("API Pagos /health", detail.Id("name"));
        Assert.Equal("POST", detail.Id("httpMethod"));
        Assert.Equal(["Authorization", "X-Env"], detail.GetProperty("headerNames").EnumerateArray().Select(h => h.GetString()));
        Assert.True(detail.GetProperty("hasBody").GetBoolean());
        Assert.Equal(600, detail.GetProperty("intervalSeconds").GetInt32());
        // Not up until the first check says so.
        Assert.Equal("pending", detail.Id("status"));
        Assert.Equal(JsonValueKind.Null, detail.GetProperty("uptime24hPercent").ValueKind);

        var assertions = detail.GetProperty("assertions").EnumerateArray().ToList();
        Assert.Equal(["statusCode", "jsonPath"], assertions.Select(a => a.Id("type")));
        Assert.Equal(
            ["assertionId", "type", "target", "operator", "expectedValue", "severity"],
            assertions[0].EnumerateObject().Select(p => p.Name));
    }

    [Fact]
    public async Task Create_OnlyRequiredFields_UsesDefaults()
    {
        using var client = fixture.CreateClientForNewUser();
        var teamId = await client.CreateTeamAsync();

        var monitor = await client.CreateMonitorAsync(teamId, new { name = "M", url = "http://example.com", httpMethod = "GET" });

        Assert.Equal(300, monitor.GetProperty("intervalSeconds").GetInt32());
        Assert.Equal(10000, monitor.GetProperty("timeoutMs").GetInt32());
        Assert.Empty(monitor.GetProperty("headerNames").EnumerateArray());
        Assert.False(monitor.GetProperty("hasBody").GetBoolean());
        Assert.Empty(monitor.GetProperty("assertions").EnumerateArray());
    }

    [Fact]
    public async Task HeadersAndBody_AreEncryptedAtRestAndNeverReturned()
    {
        using var client = fixture.CreateClientForNewUser();
        var teamId = await client.CreateTeamAsync();
        var created = await client.CreateMonitorAsync(teamId, FullBody);
        var id = Guid.Parse(created.Id("monitorId"));
        var monitors = $"/api/teams/{teamId}/monitors";

        var responses = new StringBuilder(created.GetRawText())
            .Append((await client.GetAsync(monitors, HttpStatusCode.OK)).GetRawText())
            .Append((await client.GetAsync($"{monitors}/{id}", HttpStatusCode.OK)).GetRawText())
            .Append((await client.PatchAsync($"{monitors}/{id}", new { name = "Renamed" }, HttpStatusCode.OK)).GetRawText())
            .ToString();

        // The whole row, read straight from SQL Server.
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<YuzuyDbContext>();
        var row = await ReadRowAsync(db, id);

        foreach (var secret in new[] { "secret-token", "header-value-2", "body-secret" })
        {
            Assert.DoesNotContain(secret, responses);
            Assert.DoesNotContain(secret, row);
        }

        // ...and the ciphertext is the real thing, not data loss.
        var protector = scope.ServiceProvider.GetRequiredService<ISecretProtector>();
        var monitor = await db.Monitors.AsNoTracking().SingleAsync(m => m.Id == id);
        Assert.True(protector.TryUnprotect(monitor.EncryptedHeaders!, out var headers));
        Assert.Contains("secret-token", headers);
        Assert.True(protector.TryUnprotect(monitor.EncryptedBody!, out var body));
        Assert.Equal("{\"password\":\"body-secret\"}", body);
    }

    [Fact]
    public async Task Secrets_EncryptedByTheApi_CanBeDecryptedByAnotherHostSharingTheDatabase()
    {
        var ciphertext = fixture.Factory.Services.GetRequiredService<ISecretProtector>().Protect("secret-token");

        // The worker is another process with the same registrations and database.
        var apiConfiguration = fixture.Factory.Services.GetRequiredService<IConfiguration>();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:yuzuydb"] = apiConfiguration.GetConnectionString("yuzuydb")
            })
            .Build();
        await using var otherHost = new ServiceCollection()
            .AddLogging()
            .AddInfrastructure(configuration)
            .BuildServiceProvider();

        Assert.True(otherHost.GetRequiredService<ISecretProtector>().TryUnprotect(ciphertext, out var plaintext));
        Assert.Equal("secret-token", plaintext);
    }

    private static async Task<string> ReadRowAsync(YuzuyDbContext db, Guid id)
    {
        await using var connection = new SqlConnection(db.Database.GetConnectionString());
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT * FROM Monitors WHERE Id = @id FOR JSON AUTO";
        command.Parameters.AddWithValue("@id", id);
        var json = new StringBuilder();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            json.Append(reader.GetString(0));
        }

        Assert.Contains(id.ToString(), json.ToString(), StringComparison.OrdinalIgnoreCase);
        return json.ToString();
    }

    [Fact]
    public async Task Patch_ChangesOnlyWhatIsSent()
    {
        using var client = fixture.CreateClientForNewUser();
        var teamId = await client.CreateTeamAsync();
        var created = await client.CreateMonitorAsync(teamId, FullBody);
        var url = $"/api/teams/{teamId}/monitors/{created.Id("monitorId")}";

        var renamed = await client.PatchAsync(url, new { name = "New" }, HttpStatusCode.OK);
        Assert.Equal("New", renamed.Id("name"));
        Assert.Equal(created.GetProperty("assertions").GetRawText(), renamed.GetProperty("assertions").GetRawText());
        Assert.Equal(2, renamed.GetProperty("headerNames").GetArrayLength());
        Assert.True(renamed.GetProperty("hasBody").GetBoolean());

        var replaced = await client.PatchAsync(url, new
        {
            httpMethod = "PUT",
            url = "https://other.example.com/",
            intervalSeconds = 300,
            timeoutMs = 1000,
            headers = new Dictionary<string, string> { ["X-New"] = "v" },
            assertions = new[] { new { type = "maxLatencyMs", @operator = "lessThanOrEqual", expectedValue = "500", severity = "degraded" } }
        }, HttpStatusCode.OK);
        Assert.Equal("PUT", replaced.Id("httpMethod"));
        Assert.Equal("https://other.example.com/", replaced.Id("url"));
        Assert.Equal("X-New", Assert.Single(replaced.GetProperty("headerNames").EnumerateArray()).GetString());
        Assert.Equal("maxLatencyMs", Assert.Single(replaced.GetProperty("assertions").EnumerateArray()).Id("type"));

        var cleared = await client.PatchAsync(
            url, new { headers = new Dictionary<string, string>(), body = (string?)null, assertions = Array.Empty<object>() }, HttpStatusCode.OK);
        Assert.Empty(cleared.GetProperty("headerNames").EnumerateArray());
        Assert.False(cleared.GetProperty("hasBody").GetBoolean());
        Assert.Empty(cleared.GetProperty("assertions").EnumerateArray());
    }

    [Theory]
    [InlineData("https://api.example.com/other?a=1", true)]
    [InlineData("https://API.example.com:443/other", true)]
    [InlineData("https://other.example.com/health", false)]
    [InlineData("https://api.example.com:8443/health", false)]
    [InlineData("http://api.example.com/health", false)]
    public async Task Patch_Url_KeepsStoredSecretsOnlyOnTheSameServer(string newUrl, bool keeps)
    {
        using var client = fixture.CreateClientForNewUser();
        var teamId = await client.CreateTeamAsync();
        var created = await client.CreateMonitorAsync(teamId, SecretsBody);
        var url = $"/api/teams/{teamId}/monitors/{created.Id("monitorId")}";

        await client.PatchAsync(url, new { url = newUrl }, HttpStatusCode.OK);

        var monitor = await client.GetAsync(url, HttpStatusCode.OK);
        Assert.Equal(newUrl, monitor.Id("url"));
        Assert.Equal(keeps ? 1 : 0, monitor.GetProperty("headerNames").GetArrayLength());
        Assert.Equal(keeps, monitor.GetProperty("hasBody").GetBoolean());

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var row = await scope.ServiceProvider.GetRequiredService<YuzuyDbContext>().Monitors
            .SingleAsync(m => m.Id == Guid.Parse(created.Id("monitorId")));
        Assert.Equal(keeps, row.EncryptedHeaders is not null);
        Assert.Equal(keeps, row.EncryptedBody is not null);
    }

    [Fact]
    public async Task Patch_NewServer_KeepsOnlyTheSecretsSentWithIt()
    {
        using var client = fixture.CreateClientForNewUser();
        var teamId = await client.CreateTeamAsync();
        var created = await client.CreateMonitorAsync(teamId, SecretsBody);

        var monitor = await client.PatchAsync(
            $"/api/teams/{teamId}/monitors/{created.Id("monitorId")}",
            new { url = "https://other.example.com/", headers = new Dictionary<string, string> { ["X-New"] = "v" } },
            HttpStatusCode.OK);

        Assert.Equal("X-New", Assert.Single(monitor.GetProperty("headerNames").EnumerateArray()).GetString());
        Assert.False(monitor.GetProperty("hasBody").GetBoolean());
    }

    private static readonly object SecretsBody = new
    {
        name = "Secrets",
        url = "https://api.example.com/health",
        httpMethod = "POST",
        headers = new Dictionary<string, string> { ["Authorization"] = "Bearer token" },
        body = "{}"
    };

    [Fact]
    public async Task Patch_ProjectId_CanBeSetAndCleared_ButOnlyToAProjectOfTheTeam()
    {
        using var client = fixture.CreateClientForNewUser();
        var teamId = await client.CreateTeamAsync();
        var otherTeamId = await client.CreateTeamAsync();
        var projectId = (await client.PostAsync($"/api/teams/{teamId}/projects", new { name = "P" }, HttpStatusCode.Created)).Id("projectId");
        var foreignId = (await client.PostAsync($"/api/teams/{otherTeamId}/projects", new { name = "P" }, HttpStatusCode.Created)).Id("projectId");
        var url = $"/api/teams/{teamId}/monitors/{(await client.CreateMonitorAsync(teamId)).Id("monitorId")}";

        Assert.Equal(projectId, (await client.PatchAsync(url, new { projectId }, HttpStatusCode.OK)).Id("projectId"));
        var problem = await client.PatchAsync(url, new { projectId = foreignId }, HttpStatusCode.BadRequest);
        Assert.True(problem.GetProperty("errors").TryGetProperty("projectId", out _));
        Assert.Null((await client.PatchAsync(url, new { projectId = (string?)null }, HttpStatusCode.OK)).GetProperty("projectId").GetString());
        await client.PostAsync($"/api/teams/{teamId}/monitors", ApiTestExtensions.MonitorBody(projectId: foreignId), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task NewMonitor_IsPendingUntilItsFirstCheck()
    {
        using var client = fixture.CreateClientForNewUser();
        var teamId = await client.CreateTeamAsync();
        var created = await client.CreateMonitorAsync(teamId);
        var url = $"/api/teams/{teamId}/monitors/{created.Id("monitorId")}";
        Assert.Equal("pending", created.Id("status"));

        // Pausing and resuming before any check keeps it pending.
        await client.PatchAsync(url, new { isPaused = true }, HttpStatusCode.OK);
        Assert.Equal("pending", (await client.PatchAsync(url, new { isPaused = false }, HttpStatusCode.OK)).Id("status"));

        await client.PostAsync($"{url}/check-now", null, HttpStatusCode.OK);

        var checkedMonitor = await client.GetAsync(url, HttpStatusCode.OK);
        Assert.NotEqual("pending", checkedMonitor.Id("status"));
        Assert.NotEqual(JsonValueKind.Null, checkedMonitor.GetProperty("lastCheckedAt").ValueKind);
    }

    [Fact]
    public async Task PauseAndResume_ChangeStatusAndSchedule()
    {
        using var client = fixture.CreateClientForNewUser();
        var teamId = await client.CreateTeamAsync();
        var id = (await client.CreateMonitorAsync(teamId)).Id("monitorId");
        var url = $"/api/teams/{teamId}/monitors/{id}";

        var paused = await client.PatchAsync(url, new { isPaused = true }, HttpStatusCode.OK);
        Assert.Equal("paused", paused.Id("status"));
        Assert.True(paused.GetProperty("isPaused").GetBoolean());

        // A check of a paused monitor must not bring its status back.
        await client.PostAsync($"{url}/check-now", null, HttpStatusCode.OK);
        Assert.Equal("paused", (await client.GetAsync(url, HttpStatusCode.OK)).Id("status"));

        var before = DateTimeOffset.UtcNow;
        var resumed = await client.PatchAsync(url, new { isPaused = false }, HttpStatusCode.OK);
        Assert.False(resumed.GetProperty("isPaused").GetBoolean());
        Assert.NotEqual("paused", resumed.Id("status"));

        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<YuzuyDbContext>();
        var next = (await db.Monitors.AsNoTracking().SingleAsync(m => m.Id == Guid.Parse(id))).NextRunAtUtc;
        Assert.InRange(next, before.AddSeconds(-1), DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task Create_BeyondTwentyMonitors_Returns409_CountingPausedOnes()
    {
        using var client = fixture.CreateClientForNewUser();
        var teamId = await client.CreateTeamAsync();
        var first = (await client.CreateMonitorAsync(teamId)).Id("monitorId");
        await client.PatchAsync($"/api/teams/{teamId}/monitors/{first}", new { isPaused = true }, HttpStatusCode.OK);
        for (var i = 1; i < 20; i++)
        {
            await client.CreateMonitorAsync(teamId);
        }

        var problem = await client.PostAsync($"/api/teams/{teamId}/monitors", ApiTestExtensions.MonitorBody(), HttpStatusCode.Conflict);

        Assert.Equal("The team has reached its limit of 20 monitors.", problem.Id("detail"));

        // The cap is per team: another team of the same user still has room.
        await client.CreateMonitorAsync(await client.CreateTeamAsync());

        // Deleting one frees a slot.
        await client.DeleteAsync($"/api/teams/{teamId}/monitors/{first}", HttpStatusCode.NoContent);
        await client.CreateMonitorAsync(teamId);
    }

    [Fact]
    public async Task Patch_ShorterInterval_BringsTheNextRunForward()
    {
        using var client = fixture.CreateClientForNewUser();
        var teamId = await client.CreateTeamAsync();
        var id = Guid.Parse((await client.CreateMonitorAsync(teamId, new { name = "M", url = "https://example.com", httpMethod = "GET", intervalSeconds = 86400 })).Id("monitorId"));
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<YuzuyDbContext>();
        await db.Monitors.Where(m => m.Id == id).ExecuteUpdateAsync(s => s.SetProperty(m => m.NextRunAtUtc, DateTimeOffset.UtcNow.AddDays(1)));

        await client.PatchAsync($"/api/teams/{teamId}/monitors/{id}", new { intervalSeconds = 300 }, HttpStatusCode.OK);

        var next = (await db.Monitors.AsNoTracking().SingleAsync(m => m.Id == id)).NextRunAtUtc;
        Assert.True(next <= DateTimeOffset.UtcNow.AddSeconds(300));
    }

    [Fact]
    public async Task List_FiltersByProjectAndStatus_AndOrdersByName()
    {
        using var client = fixture.CreateClientForNewUser();
        var teamId = await client.CreateTeamAsync();
        var projectId = (await client.PostAsync($"/api/teams/{teamId}/projects", new { name = "P" }, HttpStatusCode.Created)).Id("projectId");
        await client.CreateMonitorAsync(teamId, ApiTestExtensions.MonitorBody("B", projectId: projectId));
        var a = await client.CreateMonitorAsync(teamId, ApiTestExtensions.MonitorBody("A"));
        await client.PatchAsync($"/api/teams/{teamId}/monitors/{a.Id("monitorId")}", new { isPaused = true }, HttpStatusCode.OK);

        async Task<List<JsonElement>> ListAsync(string query = "") =>
            (await client.GetAsync($"/api/teams/{teamId}/monitors{query}", HttpStatusCode.OK)).GetProperty("monitors").EnumerateArray().ToList();

        var all = await ListAsync();
        Assert.Equal(["A", "B"], all.Select(m => m.Id("name")));
        Assert.Equal(
            ["monitorId", "projectId", "name", "url", "httpMethod", "intervalSeconds", "timeoutMs", "status", "isPaused",
             "lastCheckedAt", "lastTotalMs", "uptime24hPercent", "sslDaysRemaining", "createdAt", "blockedInSpainBy"],
            all[0].EnumerateObject().Select(p => p.Name));
        Assert.Equal("B", Assert.Single(await ListAsync($"?projectId={projectId}")).Id("name"));
        Assert.Equal("A", Assert.Single(await ListAsync("?status=paused")).Id("name"));
        Assert.Equal("B", Assert.Single(await ListAsync("?status=pending")).Id("name"));
        Assert.Empty(await ListAsync("?status=up"));
        Assert.Empty(await ListAsync($"?status=paused&projectId={projectId}"));
        await client.GetAsync($"/api/teams/{teamId}/monitors?status=nope", HttpStatusCode.BadRequest);
        await client.GetAsync($"/api/teams/{teamId}/monitors?projectId=nope", HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Delete_RemovesMonitorAndHistory()
    {
        using var client = fixture.CreateClientForNewUser();
        var teamId = await client.CreateTeamAsync();
        var id = (await client.CreateMonitorAsync(teamId, ApiTestExtensions.MonitorBody(url: "http://127.0.0.1/"))).Id("monitorId");
        var url = $"/api/teams/{teamId}/monitors/{id}";
        await client.PostAsync($"{url}/check-now", null, HttpStatusCode.OK);

        await client.DeleteAsync(url, HttpStatusCode.NoContent);

        await client.GetAsync(url, HttpStatusCode.NotFound);
        await client.GetAsync($"{url}/checks", HttpStatusCode.NotFound);
        await client.DeleteAsync(url, HttpStatusCode.NotFound);
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<YuzuyDbContext>();
        Assert.False(await db.CheckResults.AnyAsync(c => c.MonitorId == Guid.Parse(id)));
    }

    [Theory]
    [InlineData("name", """{"name":""}""")]
    [InlineData("name", """{"name":null}""")]
    [InlineData("url", """{"url":"not a url"}""")]
    [InlineData("url", """{"url":"/relative"}""")]
    [InlineData("url", """{"url":"ftp://example.com"}""")]
    [InlineData("url", """{"url":"file:///etc/passwd"}""")]
    [InlineData("url", """{"url":"https://user:pass@example.com"}""")]
    [InlineData("httpMethod", """{"httpMethod":"TRACE"}""")]
    [InlineData("intervalSeconds", """{"intervalSeconds":299}""")]
    [InlineData("intervalSeconds", """{"intervalSeconds":86401}""")]
    [InlineData("timeoutMs", """{"timeoutMs":999}""")]
    [InlineData("timeoutMs", """{"timeoutMs":30001}""")]
    [InlineData("headers", """{"headers":{"Bad Name":"v"}}""")]
    [InlineData("headers", """{"headers":{"X-A":"line\r\nX-Injected: 1"}}""")]
    [InlineData("headers", """{"headers":{"Content-Length":"1"}}""")]
    [InlineData("headers", """{"headers":{"X-A":"1","x-a":"2"}}""")]
    [InlineData("headers", """{"headers":{"X-A":null}}""")]
    [InlineData("assertions[0].type", """{"assertions":[{"type":"nope","operator":"equals","expectedValue":"1","severity":"down"}]}""")]
    [InlineData("assertions[0].operator", """{"assertions":[{"type":"statusCode","operator":"nope","expectedValue":"1","severity":"down"}]}""")]
    [InlineData("assertions[0].operator", """{"assertions":[{"type":"maxLatencyMs","operator":"contains","expectedValue":"1","severity":"down"}]}""")]
    [InlineData("assertions[0].severity", """{"assertions":[{"type":"statusCode","operator":"equals","expectedValue":"1","severity":"nope"}]}""")]
    [InlineData("assertions[0].target", """{"assertions":[{"type":"jsonPath","operator":"exists","severity":"down"}]}""")]
    [InlineData("assertions[0].target", """{"assertions":[{"type":"jsonPath","target":"$[","operator":"exists","severity":"down"}]}""")]
    [InlineData("assertions[0].target", """{"assertions":[{"type":"header","operator":"exists","severity":"down"}]}""")]
    [InlineData("assertions[0].expectedValue", """{"assertions":[{"type":"statusCode","operator":"equals","severity":"down"}]}""")]
    [InlineData("assertions[0].expectedValue", """{"assertions":[{"type":"statusCode","operator":"equals","expectedValue":"abc","severity":"down"}]}""")]
    [InlineData("assertions[0].expectedValue", """{"assertions":[{"type":"regex","operator":"matches","expectedValue":"(","severity":"down"}]}""")]
    public async Task Patch_InvalidField_Returns400NamingTheField(string field, string json)
    {
        using var client = fixture.CreateClientForNewUser();
        var teamId = await client.CreateTeamAsync();
        var url = $"/api/teams/{teamId}/monitors/{(await client.CreateMonitorAsync(teamId)).Id("monitorId")}";

        var problem = await client.PatchAsync(url, JsonElement.Parse(json), HttpStatusCode.BadRequest);

        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _), problem.GetRawText());
    }

    [Theory]
    [InlineData("""{"intervalSeconds":"sixty"}""")]
    [InlineData("""{"name":5}""")]
    [InlineData("""{"isPaused":"yes"}""")]
    [InlineData("""[]""")]
    public async Task Patch_WrongJsonType_Returns400ProblemDetails(string json)
    {
        using var client = fixture.CreateClientForNewUser();
        var teamId = await client.CreateTeamAsync();
        var url = $"/api/teams/{teamId}/monitors/{(await client.CreateMonitorAsync(teamId)).Id("monitorId")}";

        var problem = await client.PatchAsync(url, JsonElement.Parse(json), HttpStatusCode.BadRequest);

        Assert.Equal(400, problem.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task Create_TooManyHeadersOrTooLongBody_Returns400()
    {
        using var client = fixture.CreateClientForNewUser();
        var teamId = await client.CreateTeamAsync();
        var monitors = $"/api/teams/{teamId}/monitors";
        var headers = Enumerable.Range(0, 21).ToDictionary(i => $"X-{i}", i => "v");

        await client.PostAsync(monitors, new { name = "M", url = "https://example.com", httpMethod = "GET", headers }, HttpStatusCode.BadRequest);
        await client.PostAsync(monitors, new { name = "M", url = "https://example.com", httpMethod = "GET", body = new string('x', 65537) }, HttpStatusCode.BadRequest);
        await client.PostAsync(monitors, new { name = "M", url = "https://example.com", httpMethod = "GET", body = new string('€', 22000) }, HttpStatusCode.BadRequest);

        // Each header is within its own limit; together they are over the total.
        var longHeaders = Enumerable.Range(0, 3).ToDictionary(i => $"X-{i}", _ => new string('v', 6000));
        await client.PostAsync(monitors, new { name = "M", url = "https://example.com", httpMethod = "GET", headers = longHeaders }, HttpStatusCode.BadRequest);
        longHeaders.Remove("X-2");
        await client.PostAsync(monitors, new { name = "M", url = "https://example.com", httpMethod = "GET", headers = longHeaders, body = new string('x', 65536) }, HttpStatusCode.Created);
        await client.PostAsync(monitors, new { name = "M", url = "https://example.com/" + new string('x', 2048), httpMethod = "GET" }, HttpStatusCode.BadRequest);
        await client.PostAsync(monitors, new { name = new string('x', 121), url = "https://example.com", httpMethod = "GET" }, HttpStatusCode.BadRequest);
        await client.PostAsync(monitors, new { }, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Outsider_AndOtherTeamsMonitors_AlwaysGet404()
    {
        using var owner = fixture.CreateClientForNewUser();
        using var outsider = fixture.CreateClientForNewUser();
        var teamId = await owner.CreateTeamAsync();
        var outsiderTeamId = await outsider.CreateTeamAsync();
        var id = (await owner.CreateMonitorAsync(teamId)).Id("monitorId");

        await outsider.GetAsync($"/api/teams/{teamId}/monitors", HttpStatusCode.NotFound);
        await outsider.PostAsync($"/api/teams/{teamId}/monitors", ApiTestExtensions.MonitorBody(), HttpStatusCode.NotFound);
        foreach (var team in new[] { teamId, outsiderTeamId, Guid.NewGuid().ToString() })
        {
            var url = $"/api/teams/{team}/monitors/{id}";
            await outsider.GetAsync(url, HttpStatusCode.NotFound);
            await outsider.PatchAsync(url, new { name = "X" }, HttpStatusCode.NotFound);
            await outsider.DeleteAsync(url, HttpStatusCode.NotFound);
            await outsider.PostAsync($"{url}/check-now", null, HttpStatusCode.NotFound);
            await outsider.GetAsync($"{url}/checks", HttpStatusCode.NotFound);
        }

        Assert.Empty((await outsider.GetAsync($"/api/teams/{outsiderTeamId}/monitors", HttpStatusCode.OK)).GetProperty("monitors").EnumerateArray());
        await owner.GetAsync($"/api/teams/{teamId}/monitors/{id}", HttpStatusCode.OK);
    }

    [Fact]
    public async Task Anonymous_Gets401()
    {
        using var client = fixture.CreateAnonymousClient();

        await client.GetAsync($"/api/teams/{Guid.NewGuid()}/monitors", HttpStatusCode.Unauthorized);
        await client.GetAsync($"/api/teams/{Guid.NewGuid()}/projects", HttpStatusCode.Unauthorized);
    }
}
