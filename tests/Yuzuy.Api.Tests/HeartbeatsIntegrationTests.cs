using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Yuzuy.Application.Checks;
using Yuzuy.Application.Common;
using Yuzuy.Application.Heartbeats;
using Yuzuy.Domain.Monitors;
using Yuzuy.Infrastructure.Persistence;

namespace Yuzuy.Api.Tests;

[Collection(ApiTestCollection.Name)]
public sealed class HeartbeatsIntegrationTests(YuzuyApiFixture fixture) : IAsyncLifetime
{
    private readonly MovableClock _clock = new();
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;
    private HttpClient _job = null!;
    private string _teamId = null!;

    public async Task InitializeAsync()
    {
        _factory = fixture.Factory.WithWebHostBuilder(b =>
            b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(_clock)));
        var id = Guid.NewGuid().ToString("N");
        _client = YuzuyApiFixture.CreateClientForUser(_factory, $"oid-{id}", $"{id}@getyuzuy.com", "Heartbeats");
        _job = _factory.CreateClient();
        _teamId = await _client.CreateTeamAsync();
        await WithDbAsync(db => db.Monitors.ExecuteDeleteAsync());
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        _job.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task NewHeartbeat_IsPendingAndNeverDue_UntilItsFirstPing()
    {
        var heartbeat = await CreateAsync();

        Assert.Equal("pending", heartbeat.Id("status"));
        Assert.Matches("^/hb/[A-Za-z0-9_-]{22}$", heartbeat.Id("pingPath"));
        Assert.Equal(JsonValueKind.Null, heartbeat.GetProperty("nextPingDueAt").ValueKind);
        _clock.Advance(TimeSpan.FromDays(60));
        Assert.Empty(await ClaimAsync());

        await PingAsync(heartbeat);

        var up = await GetAsync(heartbeat);
        Assert.Equal("up", up.Id("status"));
        Assert.Equal(_clock.Now.AddSeconds(3600 + 300), up.GetProperty("nextPingDueAt").GetDateTimeOffset(), TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task MissedPing_OpensAnIncident_AndTheNextPingResolvesIt()
    {
        var heartbeat = await CreateAsync();
        await PingAsync(heartbeat);

        _clock.Advance(TimeSpan.FromSeconds(3600 + 299));
        Assert.Empty(await ClaimAsync());
        _clock.Advance(TimeSpan.FromSeconds(2));
        var claimed = Assert.Single(await ClaimAsync());
        Assert.Equal(MonitorStatus.Down, (await RunScheduledAsync(claimed))!.Status);

        Assert.Equal("down", (await GetAsync(heartbeat)).Id("status"));
        var open = await SingleIncidentAsync();
        Assert.Equal("open", open.Id("status"));
        Assert.Equal("heartbeat", open.Id("monitorKind"));
        Assert.StartsWith("No ping arrived in time. Last one:", open.Id("errorSummary"));
        // Published apps require a non-null URL.
        var detail = await _client.GetAsync($"/api/teams/{_teamId}/incidents/{open.Id("incidentId")}", HttpStatusCode.OK);
        Assert.Equal("", detail.Id("monitorUrl"));

        await PingAsync(heartbeat);

        Assert.Equal("up", (await GetAsync(heartbeat)).Id("status"));
        Assert.Equal("resolved", (await SingleIncidentAsync()).Id("status"));
        Assert.Equal(["up", "down", "up"], await EventStatusesAsync(heartbeat));
    }

    [Fact]
    public async Task PingAfterTheWorkerClaimedIt_Wins()
    {
        var heartbeat = await CreateAsync();
        await PingAsync(heartbeat);
        _clock.Advance(TimeSpan.FromHours(2));
        var claimed = Assert.Single(await ClaimAsync());

        // Between the worker's read and its write is the same as before the read for the store: the deadline moved.
        await PingAsync(heartbeat);
        var recorded = await WithServiceAsync<ICheckStore, RecordCheckResult>(store => store.TryRecordAsync(
            new CheckResult { TeamId = claimed.TeamId, MonitorId = claimed.MonitorId, ExecutedAtUtc = _clock.Now, Status = MonitorStatus.Down },
            new CheckOutcome(), "late", _clock.Now, HeartbeatSignal.Missed, null, CancellationToken.None));

        Assert.False(recorded.Recorded);
        Assert.Equal("up", (await GetAsync(heartbeat)).Id("status"));
    }

    [Fact]
    public async Task Fail_OpensAnIncidentAtOnce()
    {
        var heartbeat = await CreateAsync();

        await PingAsync(heartbeat, "/fail");

        Assert.Equal("down", (await GetAsync(heartbeat)).Id("status"));
        Assert.Equal("The job reported a failure.", (await SingleIncidentAsync()).Id("errorSummary"));
    }

    [Fact]
    public async Task RepeatedPings_MoveTheDeadline_WithoutFillingTheHistory()
    {
        var heartbeat = await CreateAsync();
        await PingAsync(heartbeat);
        _clock.Advance(TimeSpan.FromMinutes(1));
        await PingAsync(heartbeat);

        Assert.Single(await EventStatusesAsync(heartbeat));
        var current = await GetAsync(heartbeat);
        Assert.Equal(_clock.Now, current.GetProperty("lastPingAt").GetDateTimeOffset(), TimeSpan.FromSeconds(1));
        Assert.Equal(_clock.Now.AddSeconds(3900), current.GetProperty("nextPingDueAt").GetDateTimeOffset(), TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task FlappingJob_IsCappedPerHour()
    {
        var heartbeat = await CreateAsync();
        var target = Guid.Parse(heartbeat.Id("monitorId"));
        await PingAsync(heartbeat);
        await WithDbAsync(async db =>
        {
            for (var i = 1; i < PingHandler.MaxRecordsPerHour; i++)
            {
                db.CheckResults.Add(new CheckResult
                {
                    TeamId = Guid.Parse(_teamId), MonitorId = target, ExecutedAtUtc = _clock.Now.AddMinutes(-10), Status = MonitorStatus.Up
                });
            }

            return await db.SaveChangesAsync();
        });

        await PingAsync(heartbeat, "/fail", HttpStatusCode.TooManyRequests);

        // The cap never costs a healthy job its deadline or its recovery.
        _clock.Advance(TimeSpan.FromMinutes(5));
        await PingAsync(heartbeat);
        Assert.Equal(_clock.Now.AddSeconds(3900), await DeadlineAsync(heartbeat), TimeSpan.FromSeconds(1));
        await WithDbAsync(db => db.Monitors.Where(m => m.Id == target)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.Status, MonitorStatus.Down)));
        await PingAsync(heartbeat);
        Assert.Equal("up", (await GetAsync(heartbeat)).Id("status"));

        _clock.Advance(TimeSpan.FromMinutes(61));
        await PingAsync(heartbeat, "/fail");
    }

    [Fact]
    public async Task ReleasingTheLease_KeepsADeadlineMovedByAPing()
    {
        var heartbeat = await CreateAsync();
        await PingAsync(heartbeat);
        _clock.Advance(TimeSpan.FromHours(2));
        var claimed = Assert.Single(await ClaimAsync());
        await PingAsync(heartbeat);

        await WithServiceAsync<ICheckStore, bool>(async store =>
        {
            await store.RescheduleAsync(claimed, _clock.Now.AddMinutes(1), CancellationToken.None);
            return true;
        });

        Assert.Equal(_clock.Now.AddSeconds(3900), await DeadlineAsync(heartbeat), TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task RecoveringWhilePaused_ResolvesTheIncidentOnResume()
    {
        var heartbeat = await CreateAsync();
        await PingAsync(heartbeat, "/fail");
        await _client.PatchAsync(Url(heartbeat), new { isPaused = true }, HttpStatusCode.OK);
        await PingAsync(heartbeat);

        var resumed = await _client.PatchAsync(Url(heartbeat), new { isPaused = false }, HttpStatusCode.OK);

        Assert.Equal("up", resumed.Id("status"));
        Assert.Equal("resolved", (await SingleIncidentAsync()).Id("status"));
    }

    [Fact]
    public async Task ResumingAfterTheHistoryIsPruned_StaysDown()
    {
        var heartbeat = await CreateAsync();
        await PingAsync(heartbeat, "/fail");
        await _client.PatchAsync(Url(heartbeat), new { isPaused = true }, HttpStatusCode.OK);
        await WithDbAsync(db => db.CheckResults.ExecuteDeleteAsync());

        var resumed = await _client.PatchAsync(Url(heartbeat), new { isPaused = false }, HttpStatusCode.OK);

        Assert.Equal("down", resumed.Id("status"));
        Assert.Equal("open", (await SingleIncidentAsync()).Id("status"));
    }

    [Fact]
    public async Task Projects_CountHeartbeatsApart()
    {
        var project = await _client.PostAsync($"/api/teams/{_teamId}/projects", new { name = "Jobs" }, HttpStatusCode.Created);
        var projectId = project.Id("projectId");
        await _client.PostAsync(
            $"/api/teams/{_teamId}/heartbeats", new { projectId, name = "h", periodSeconds = 3600 }, HttpStatusCode.Created);

        var listed = Assert.Single((await _client.GetAsync($"/api/teams/{_teamId}/projects", HttpStatusCode.OK))
            .GetProperty("projects").EnumerateArray());

        Assert.Equal(0, listed.GetProperty("monitorCount").GetInt32());
        Assert.Equal(1, listed.GetProperty("heartbeatCount").GetInt32());
    }

    [Fact]
    public async Task TooManyPings_AreLimitedPerToken()
    {
        var noisy = await CreateAsync();
        var other = await CreateAsync("other");
        for (var i = 0; i < RequestLimits.PingBurst; i++)
        {
            await PingAsync(noisy);
        }

        // More than the address allows, and all from the same one: the loop must not take its neighbour down.
        var refused = 0;
        for (var i = 0; i < RequestLimits.PingAddressBurst * 2; i++)
        {
            using var response = await _job.PostAsync(noisy.Id("pingPath"), null);
            refused += response.StatusCode == HttpStatusCode.TooManyRequests ? 1 : 0;
        }

        // A few get through as the token's allowance refills.
        Assert.InRange(refused, RequestLimits.PingAddressBurst, RequestLimits.PingAddressBurst * 2);

        await PingAsync(other);
    }

    [Fact]
    public async Task Paused_NeverAlerts_AndResumingGivesAWholePeriod()
    {
        var heartbeat = await CreateAsync();
        await PingAsync(heartbeat);
        await _client.PatchAsync(Url(heartbeat), new { isPaused = true }, HttpStatusCode.OK);
        _clock.Advance(TimeSpan.FromDays(3));
        Assert.Empty(await ClaimAsync());
        await PingAsync(heartbeat);
        Assert.Equal("paused", (await GetAsync(heartbeat)).Id("status"));

        var resumed = await _client.PatchAsync(Url(heartbeat), new { isPaused = false }, HttpStatusCode.OK);

        Assert.Equal("up", resumed.Id("status"));
        Assert.Equal(_clock.Now.AddSeconds(3900), resumed.GetProperty("nextPingDueAt").GetDateTimeOffset(), TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task Update_ChangesTheSchedule_AndValidates()
    {
        var heartbeat = await CreateAsync();
        await PingAsync(heartbeat);

        var updated = await _client.PatchAsync(Url(heartbeat), new { name = "Weekly", periodSeconds = 604800, graceSeconds = 7200 }, HttpStatusCode.OK);

        Assert.Equal("Weekly", updated.Id("name"));
        Assert.Equal(_clock.Now.AddSeconds(612000), updated.GetProperty("nextPingDueAt").GetDateTimeOffset(), TimeSpan.FromSeconds(1));
        var errors = await _client.PatchAsync(Url(heartbeat), new { name = "", periodSeconds = 299, graceSeconds = 59 }, HttpStatusCode.BadRequest);
        Assert.Equal(["graceSeconds", "name", "periodSeconds"], errors.GetProperty("errors").EnumerateObject().Select(e => e.Name).Order());
    }

    [Fact]
    public async Task RotatingTheToken_StopsTheOldOne()
    {
        var old = await CreateAsync();

        var rotated = await _client.PostAsync($"{Url(old)}/rotate-token", null, HttpStatusCode.OK);

        await PingAsync(old, "", HttpStatusCode.NotFound);
        await PingAsync(rotated);
    }

    [Fact]
    public async Task UnknownTokensAndGet_AreRefused()
    {
        var heartbeat = await CreateAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await _job.PostAsync($"/hb/{new string('x', PingToken.Length)}", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _job.PostAsync("/hb/short", null)).StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await _job.GetAsync(heartbeat.Id("pingPath"))).StatusCode);
    }

    [Fact]
    public async Task MonitorRoutes_DoNotShowHeartbeats()
    {
        var id = (await CreateAsync()).Id("monitorId");
        var asMonitor = $"/api/teams/{_teamId}/monitors/{id}";

        var list = await _client.GetAsync($"/api/teams/{_teamId}/monitors", HttpStatusCode.OK);
        Assert.Empty(list.GetProperty("monitors").EnumerateArray());
        await _client.GetAsync(asMonitor, HttpStatusCode.NotFound);
        await _client.GetAsync($"{asMonitor}/stats", HttpStatusCode.NotFound);
        await _client.PatchAsync(asMonitor, new { name = "x" }, HttpStatusCode.NotFound);
        await _client.PostAsync($"{asMonitor}/check-now", null, HttpStatusCode.NotFound);
        await _client.DeleteAsync(asMonitor, HttpStatusCode.NotFound);

        var monitorId = (await _client.CreateMonitorAsync(_teamId)).Id("monitorId");
        await _client.GetAsync($"/api/teams/{_teamId}/heartbeats/{monitorId}", HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Listing_LeavesTheTokenOut()
    {
        var heartbeat = await CreateAsync();

        var list = await _client.GetAsync($"/api/teams/{_teamId}/heartbeats", HttpStatusCode.OK);

        Assert.Single(list.GetProperty("heartbeats").EnumerateArray());
        Assert.DoesNotContain(heartbeat.Id("pingPath")["/hb/".Length..], list.GetRawText());
    }

    [Fact]
    public async Task HeartbeatsCountTowardsTheTeamLimit()
    {
        for (var i = 0; i < 19; i++)
        {
            await CreateAsync($"h{i}");
        }

        await _client.CreateMonitorAsync(_teamId);
        await _client.PostAsync($"/api/teams/{_teamId}/heartbeats", Body("one too many"), HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task OtherTeams_Get404()
    {
        var heartbeat = await CreateAsync();
        using var stranger = YuzuyApiFixture.CreateClientForUser(_factory, $"oid-{Guid.NewGuid():N}", $"{Guid.NewGuid():N}@getyuzuy.com", "Stranger");
        var ownTeam = await stranger.CreateTeamAsync();
        var id = heartbeat.Id("monitorId");

        await stranger.GetAsync(Url(heartbeat), HttpStatusCode.NotFound);
        foreach (var route in new[] { $"heartbeats/{id}", $"heartbeats/{id}/events" })
        {
            await stranger.GetAsync($"/api/teams/{ownTeam}/{route}", HttpStatusCode.NotFound);
        }

        await stranger.PatchAsync($"/api/teams/{ownTeam}/heartbeats/{id}", new { name = "x" }, HttpStatusCode.NotFound);
        await stranger.PostAsync($"/api/teams/{ownTeam}/heartbeats/{id}/rotate-token", null, HttpStatusCode.NotFound);
        await stranger.DeleteAsync($"/api/teams/{ownTeam}/heartbeats/{id}", HttpStatusCode.NotFound);
        await _client.DeleteAsync(Url(heartbeat), HttpStatusCode.NoContent);
        await PingAsync(heartbeat, "", HttpStatusCode.NotFound);
    }

    private static object Body(string name) => new { name, periodSeconds = 3600, graceSeconds = 300 };

    private Task<JsonElement> CreateAsync(string name = "Nightly backup") =>
        _client.PostAsync($"/api/teams/{_teamId}/heartbeats", Body(name), HttpStatusCode.Created);

    private string Url(JsonElement heartbeat) => $"/api/teams/{_teamId}/heartbeats/{heartbeat.Id("monitorId")}";

    private Task<JsonElement> GetAsync(JsonElement heartbeat) => _client.GetAsync(Url(heartbeat), HttpStatusCode.OK);

    private async Task PingAsync(JsonElement heartbeat, string suffix = "", HttpStatusCode expected = HttpStatusCode.NoContent) =>
        Assert.Equal(expected, (await _job.PostAsync(heartbeat.Id("pingPath") + suffix, null)).StatusCode);

    private async Task<DateTimeOffset> DeadlineAsync(JsonElement heartbeat) =>
        (await GetAsync(heartbeat)).GetProperty("nextPingDueAt").GetDateTimeOffset();

    private async Task<JsonElement> SingleIncidentAsync() =>
        Assert.Single((await _client.GetAsync($"/api/teams/{_teamId}/incidents", HttpStatusCode.OK)).GetProperty("incidents").EnumerateArray());

    private async Task<string[]> EventStatusesAsync(JsonElement heartbeat) =>
        [.. (await _client.GetAsync($"{Url(heartbeat)}/events", HttpStatusCode.OK)).GetProperty("events").EnumerateArray().Select(e => e.Id("status"))];

    private Task<IReadOnlyList<MonitorRef>> ClaimAsync() =>
        WithServiceAsync<ICheckStore, IReadOnlyList<MonitorRef>>(s =>
            s.ClaimDueAsync(10, _clock.Now, _clock.Now.AddMinutes(3), CancellationToken.None));

    private Task<CheckResult?> RunScheduledAsync(MonitorRef monitor) =>
        WithServiceAsync<CheckExecutor, CheckResult?>(e => e.RunScheduledAsync(monitor, CancellationToken.None));

    private Task<T> WithDbAsync<T>(Func<YuzuyDbContext, Task<T>> action) => WithServiceAsync(action);

    private async Task<T> WithServiceAsync<TService, T>(Func<TService, Task<T>> action) where TService : notnull
    {
        using var scope = _factory.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<TService>());
    }

    private sealed class MovableClock : TimeProvider
    {
        public DateTimeOffset Now { get; private set; } = DateTimeOffset.UtcNow;

        public void Advance(TimeSpan by) => Now += by;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
