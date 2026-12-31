using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Yuzuy.Application.Alerts;
using Yuzuy.Application.Checks;
using Yuzuy.Application.Common;
using Yuzuy.Application.Stats;
using Yuzuy.Domain.Incidents;
using Yuzuy.Domain.Monitors;
using Yuzuy.Infrastructure.Persistence;

namespace Yuzuy.Api.Tests;

[Collection(ApiTestCollection.Name)]
public sealed class IncidentsAndStatsIntegrationTests(YuzuyApiFixture fixture)
{
    [Fact]
    public async Task IncidentLifecycle_OpenEscalateAcknowledgeResolve_WithSnapshotsAndConflictOnResolved()
    {
        var runner = new FakeCheckRunner();
        var push = new RecordingPushSender();
        await using var factory = WithTestDoubles(runner, push);

        using var owner = YuzuyApiFixture.CreateClientForUser(factory, "oid-inc-owner", "owner-inc@getyuzuy.com", "Ada Lovelace");
        using var member = YuzuyApiFixture.CreateClientForUser(factory, "oid-inc-member", "member-inc@getyuzuy.com", "Grace Hopper");

        var teamId = await owner.CreateTeamAsync();
        await member.GetAsync("/api/me", HttpStatusCode.OK);
        var invite = await owner.PostAsync($"/api/teams/{teamId}/invitations", new { email = "member-inc@getyuzuy.com" }, HttpStatusCode.Created);
        await member.PostAsync($"/api/invitations/{invite.Id("invitationId")}/accept", null, HttpStatusCode.OK);

        // Register a push device for owner so we can verify alert events too.
        var installId = Guid.NewGuid();
        var putDevice = await owner.PutAsJsonAsync($"/api/me/devices/{installId}", new { platform = "android", pushToken = "tok-lifecycle" });
        Assert.Equal(HttpStatusCode.NoContent, putDevice.StatusCode);

        var monitor = await owner.CreateMonitorAsync(teamId, new
        {
            name = "Checkout API",
            url = "https://api.example.com/v1/checkout/health",
            httpMethod = "GET",
            headers = new Dictionary<string, string> { ["Authorization"] = "Bearer super-secret-request-token" },
            intervalSeconds = 300,
            timeoutMs = 10000,
            assertions = new object[]
            {
                new { type = "statusCode", @operator = "equals", expectedValue = "200", severity = "down" },
                new { type = "maxLatencyMs", @operator = "lessThanOrEqual", expectedValue = "200", severity = "degraded" }
            }
        });
        var monitorId = monitor.Id("monitorId");
        var checkNowUrl = $"/api/teams/{teamId}/monitors/{monitorId}/check-now";

        // 1. Initial UP check captures lastOkSnapshot
        runner.Next = new CheckOutcome
        {
            HttpStatusCode = 200,
            TotalMs = 80,
            ResponseHeaders = new Dictionary<string, string> { ["content-type"] = "application/json", ["x-region"] = "westeurope" },
            ResponseBody = "{\"status\":\"ok\",\"db\":\"connected\"}"
        };
        await owner.PostAsync(checkNowUrl, null, HttpStatusCode.OK);
        Assert.Empty(push.Sent);

        // 2. Degraded check opens incident with lastOkSnapshot and failureSnapshot
        runner.Next = new CheckOutcome
        {
            HttpStatusCode = 200,
            TotalMs = 350,
            ResponseHeaders = new Dictionary<string, string> { ["content-type"] = "application/json" },
            ResponseBody = "{\"status\":\"slow\"}"
        };
        await owner.PostAsync(checkNowUrl, null, HttpStatusCode.OK);

        var list = await owner.GetAsync($"/api/teams/{teamId}/incidents?monitorId={monitorId}&status=open", HttpStatusCode.OK);
        var openItem = Assert.Single(list.GetProperty("incidents").EnumerateArray());
        var incidentId = openItem.Id("incidentId");
        Assert.Equal("open", openItem.Id("status"));
        Assert.Equal("degraded", openItem.Id("severity"));
        Assert.Equal("Checkout API", openItem.Id("monitorName"));

        var openAlert = Assert.Single(push.Sent);
        Assert.Equal("incident_opened", openAlert.Message.Data["type"]);
        Assert.Equal(teamId, openAlert.Message.Data["teamId"]);
        Assert.Equal(monitorId, openAlert.Message.Data["monitorId"]);
        Assert.Equal(incidentId, openAlert.Message.Data["incidentId"]);

        // 3. Down check escalates the open incident to Down and updates failureSnapshot
        runner.Next = new CheckOutcome
        {
            HttpStatusCode = 503,
            TotalMs = 120,
            ResponseHeaders = new Dictionary<string, string> { ["retry-after"] = "30" },
            ResponseBody = "{\"status\":\"error\",\"code\":\"DB_POOL_EXHAUSTED\"}"
        };
        await owner.PostAsync(checkNowUrl, null, HttpStatusCode.OK);

        var detail = await owner.GetAsync($"/api/teams/{teamId}/incidents/{incidentId}", HttpStatusCode.OK);
        Assert.Equal("down", detail.Id("severity"));
        Assert.Equal("https://api.example.com/v1/checkout/health", detail.Id("monitorUrl"));
        Assert.Equal(200, detail.GetProperty("lastOkSnapshot").GetProperty("httpStatusCode").GetInt32());
        Assert.Equal("{\"status\":\"ok\",\"db\":\"connected\"}", detail.GetProperty("lastOkSnapshot").Id("body"));
        Assert.Equal("westeurope", detail.GetProperty("lastOkSnapshot").GetProperty("headers").Id("x-region"));
        Assert.Equal(503, detail.GetProperty("failureSnapshot").GetProperty("httpStatusCode").GetInt32());
        Assert.Equal("{\"status\":\"error\",\"code\":\"DB_POOL_EXHAUSTED\"}", detail.GetProperty("failureSnapshot").Id("body"));
        Assert.Equal("30", detail.GetProperty("failureSnapshot").GetProperty("headers").Id("retry-after"));
        Assert.DoesNotContain("super-secret-request-token", detail.GetRawText());

        Assert.Equal(2, push.Sent.Count);
        Assert.Equal("incident_escalated", push.Sent[1].Message.Data["type"]);

        // Repeated Down check does not open a second incident or send another alert
        await owner.PostAsync(checkNowUrl, null, HttpStatusCode.OK);
        Assert.Equal(2, push.Sent.Count);

        // 4. Acknowledge as member, then verify idempotent second acknowledge as owner
        var ack1 = await member.PostAsync($"/api/teams/{teamId}/incidents/{incidentId}/acknowledge", null, HttpStatusCode.OK);
        var ackAt = ack1.GetProperty("acknowledgedAt").GetDateTimeOffset();
        Assert.Equal("Grace Hopper", ack1.GetProperty("acknowledgedBy").Id("displayName"));

        var ack2 = await owner.PostAsync($"/api/teams/{teamId}/incidents/{incidentId}/acknowledge", null, HttpStatusCode.OK);
        Assert.Equal(ackAt, ack2.GetProperty("acknowledgedAt").GetDateTimeOffset());
        Assert.Equal("Grace Hopper", ack2.GetProperty("acknowledgedBy").Id("displayName"));

        // 5. Up check resolves the incident and sends incident_resolved
        runner.Next = new CheckOutcome { HttpStatusCode = 200, TotalMs = 60, ResponseBody = "{\"status\":\"ok\"}" };
        await owner.PostAsync(checkNowUrl, null, HttpStatusCode.OK);

        var resolved = await owner.GetAsync($"/api/teams/{teamId}/incidents/{incidentId}", HttpStatusCode.OK);
        Assert.Equal("resolved", resolved.Id("status"));
        Assert.NotEqual(JsonValueKind.Null, resolved.GetProperty("resolvedAt").ValueKind);
        Assert.Equal(3, push.Sent.Count);
        Assert.Equal("incident_resolved", push.Sent[2].Message.Data["type"]);

        // 6. Acknowledging a resolved incident returns 409 Conflict with Spanish detail
        var conflict = await owner.PostAsync($"/api/teams/{teamId}/incidents/{incidentId}/acknowledge", null, HttpStatusCode.Conflict);
        Assert.Equal("The incident is already resolved.", conflict.Id("detail"));

        // 7. Transport error (no HTTP status) opens a new incident with null failureSnapshot
        runner.Next = new CheckOutcome { Error = "The connection timed out.", TotalMs = 10000 };
        await owner.PostAsync(checkNowUrl, null, HttpStatusCode.OK);

        var openAfterTransport = await owner.GetAsync($"/api/teams/{teamId}/incidents?status=open", HttpStatusCode.OK);
        var transportIncidentId = Assert.Single(openAfterTransport.GetProperty("incidents").EnumerateArray()).Id("incidentId");
        var transportDetail = await owner.GetAsync($"/api/teams/{teamId}/incidents/{transportIncidentId}", HttpStatusCode.OK);
        Assert.Equal(JsonValueKind.Null, transportDetail.GetProperty("failureSnapshot").ValueKind);
        Assert.NotEqual(JsonValueKind.Null, transportDetail.GetProperty("lastOkSnapshot").ValueKind);

        // Validation checks on list filters
        await owner.GetAsync($"/api/teams/{teamId}/incidents?status=invalid", HttpStatusCode.BadRequest);
        await owner.GetAsync($"/api/teams/{teamId}/incidents?limit=0", HttpStatusCode.BadRequest);
        await owner.GetAsync($"/api/teams/{teamId}/incidents?limit=101", HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CrossTeamIsolation_Returns404OnAllIncidentAndStatsEndpoints()
    {
        var runner = new FakeCheckRunner { Next = new CheckOutcome { Error = "Connection refused", TotalMs = 10 } };
        await using var factory = WithTestDoubles(runner, new RecordingPushSender());

        using var teamAUser = YuzuyApiFixture.CreateClientForUser(factory, "oid-iso-a", "iso-a@getyuzuy.com", "User A");
        using var teamBUser = YuzuyApiFixture.CreateClientForUser(factory, "oid-iso-b", "iso-b@getyuzuy.com", "User B");

        var teamA = await teamAUser.CreateTeamAsync();
        var teamB = await teamBUser.CreateTeamAsync();

        var monitorA = (await teamAUser.CreateMonitorAsync(teamA)).Id("monitorId");
        await teamAUser.PostAsync($"/api/teams/{teamA}/monitors/{monitorA}/check-now", null, HttpStatusCode.OK);
        var incidentA = (await teamAUser.GetAsync($"/api/teams/{teamA}/incidents", HttpStatusCode.OK))
            .GetProperty("incidents")[0].Id("incidentId");

        // Non-member accessing team A directly -> 404
        await teamBUser.GetAsync($"/api/teams/{teamA}/incidents", HttpStatusCode.NotFound);
        await teamBUser.GetAsync($"/api/teams/{teamA}/incidents/{incidentA}", HttpStatusCode.NotFound);
        await teamBUser.PostAsync($"/api/teams/{teamA}/incidents/{incidentA}/acknowledge", null, HttpStatusCode.NotFound);
        await teamBUser.GetAsync($"/api/teams/{teamA}/monitors/{monitorA}/stats", HttpStatusCode.NotFound);

        // Member of team B probing team A's incidentId/monitorId under team B -> 404
        await teamBUser.GetAsync($"/api/teams/{teamB}/incidents/{incidentA}", HttpStatusCode.NotFound);
        await teamBUser.PostAsync($"/api/teams/{teamB}/incidents/{incidentA}/acknowledge", null, HttpStatusCode.NotFound);
        await teamBUser.GetAsync($"/api/teams/{teamB}/monitors/{monitorA}/stats", HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task MonitorStats_RollupAndRetention_AggregatesBucketsAndPrunesOldChecks()
    {
        using var client = fixture.CreateClientForNewUser();
        var teamId = await client.CreateTeamAsync();
        var monitorId = (await client.CreateMonitorAsync(teamId)).Id("monitorId");
        var teamGuid = Guid.Parse(teamId);
        var monitorGuid = Guid.Parse(monitorId);

        var now = DateTimeOffset.UtcNow;
        var currentHour = MonitorHourlyStat.TruncateToHour(now);
        var prevHour = currentHour.AddHours(-1);

        using (var scope = fixture.Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<YuzuyDbContext>();
            db.CheckResults.AddRange(
                // Previous hour: 2 checks (1 up, 1 degraded) -> uptime 50%, avg 200, p95 300, max 300
                new CheckResult { TeamId = teamGuid, MonitorId = monitorGuid, ExecutedAtUtc = prevHour.AddMinutes(5), Status = MonitorStatus.Up, TotalMs = 100 },
                new CheckResult { TeamId = teamGuid, MonitorId = monitorGuid, ExecutedAtUtc = prevHour.AddMinutes(25), Status = MonitorStatus.Degraded, TotalMs = 300 },
                // Current hour: 2 checks (2 up) -> uptime 100%, avg 150, p95 200, max 200
                new CheckResult { TeamId = teamGuid, MonitorId = monitorGuid, ExecutedAtUtc = currentHour.AddMinutes(1), Status = MonitorStatus.Up, TotalMs = 100 },
                new CheckResult { TeamId = teamGuid, MonitorId = monitorGuid, ExecutedAtUtc = currentHour.AddMinutes(2), Status = MonitorStatus.Up, TotalMs = 200 },
                // Older than 30 days -> must be pruned by retention
                new CheckResult { TeamId = teamGuid, MonitorId = monitorGuid, ExecutedAtUtc = now.AddDays(-31), Status = MonitorStatus.Up, TotalMs = 50 });
            await db.SaveChangesAsync();

            var rollup = scope.ServiceProvider.GetRequiredService<MonitorStatsRollupService>();
            var summary = await rollup.RollupAndPruneAsync();
            Assert.True(summary.BucketsUpserted >= 2);
            Assert.True(summary.ChecksPruned >= 1);

            var remainingOld = await db.CheckResults.CountAsync(c => c.MonitorId == monitorGuid && c.ExecutedAtUtc < now.AddDays(-30));
            Assert.Equal(0, remainingOld);
            var remainingRecent = await db.CheckResults.CountAsync(c => c.MonitorId == monitorGuid);
            Assert.Equal(4, remainingRecent);
        }

        var response = await client.GetAsync($"/api/teams/{teamId}/monitors/{monitorId}/stats?hours=24", HttpStatusCode.OK);
        Assert.Equal(monitorId, response.Id("monitorId"));
        Assert.Equal(24, response.GetProperty("hours").GetInt32());

        var buckets = response.GetProperty("buckets").EnumerateArray().ToList();
        Assert.Equal(2, buckets.Count);
        Assert.Equal(prevHour, buckets[0].GetProperty("bucketStart").GetDateTimeOffset());
        Assert.Equal(2, buckets[0].GetProperty("totalChecks").GetInt32());
        Assert.Equal(1, buckets[0].GetProperty("upChecks").GetInt32());
        Assert.Equal(1, buckets[0].GetProperty("degradedChecks").GetInt32());
        Assert.Equal(0, buckets[0].GetProperty("downChecks").GetInt32());
        Assert.Equal(50.0, buckets[0].GetProperty("uptimePercent").GetDouble());
        Assert.Equal(200, buckets[0].GetProperty("avgTotalMs").GetInt32());
        Assert.Equal(300, buckets[0].GetProperty("p95TotalMs").GetInt32());
        Assert.Equal(300, buckets[0].GetProperty("maxTotalMs").GetInt32());

        Assert.Equal(currentHour, buckets[1].GetProperty("bucketStart").GetDateTimeOffset());
        Assert.Equal(100.0, buckets[1].GetProperty("uptimePercent").GetDouble());

        // Validation on hours
        await client.GetAsync($"/api/teams/{teamId}/monitors/{monitorId}/stats?hours=0", HttpStatusCode.BadRequest);
        await client.GetAsync($"/api/teams/{teamId}/monitors/{monitorId}/stats?hours=721", HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task OpeningIncidents_KeepsTheNewestPerMonitorAndTheirSnapshots()
    {
        using var client = fixture.CreateClientForNewUser();
        var teamId = await client.CreateTeamAsync();
        var flapping = new MonitorRef(Guid.Parse(teamId), Guid.Parse((await client.CreateMonitorAsync(teamId)).Id("monitorId")));
        var other = new MonitorRef(flapping.TeamId, Guid.Parse((await client.CreateMonitorAsync(teamId)).Id("monitorId")));
        var start = DateTimeOffset.UtcNow.AddDays(-1);

        await RecordAsync(other, start, MonitorStatus.Up);
        await RecordAsync(other, start.AddMinutes(1), MonitorStatus.Down);
        await RecordAsync(other, start.AddMinutes(2), MonitorStatus.Up);

        const int opened = IncidentRetention.MaxPerMonitor + 5;
        for (var i = 0; i < opened; i++)
        {
            await RecordAsync(flapping, start.AddMinutes(2 * i), MonitorStatus.Up);
            await RecordAsync(flapping, start.AddMinutes((2 * i) + 1), MonitorStatus.Down);
        }

        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<YuzuyDbContext>();
        var kept = await db.Incidents.AsNoTracking()
            .Where(i => i.MonitorId == flapping.MonitorId)
            .OrderByDescending(i => i.StartedAtUtc)
            .ToListAsync();

        Assert.Equal(IncidentRetention.MaxPerMonitor, kept.Count);
        Assert.Equal(IncidentStatus.Open, kept[0].Status);
        Assert.Equal(start.AddMinutes((2 * (opened - 1)) + 1), kept[0].StartedAtUtc);
        Assert.All(kept.Take(IncidentRetention.MaxWithSnapshotsPerMonitor), i =>
        {
            Assert.NotNull(i.LastOkSnapshot);
            Assert.NotNull(i.FailureSnapshot);
        });
        Assert.All(kept.Skip(IncidentRetention.MaxWithSnapshotsPerMonitor), i =>
        {
            Assert.Null(i.LastOkSnapshot);
            Assert.Null(i.FailureSnapshot);
            Assert.Equal("full error", i.ErrorSummary);
        });

        var untouched = await db.Incidents.AsNoTracking().SingleAsync(i => i.MonitorId == other.MonitorId);
        Assert.NotNull(untouched.FailureSnapshot);
    }

    [Fact]
    public async Task Retention_ClearsOldResolvedSnapshotsAndBuckets_KeepsTheIncident()
    {
        using var client = fixture.CreateClientForNewUser();
        var teamId = await client.CreateTeamAsync();
        var now = DateTimeOffset.UtcNow;
        var monitors = new List<MonitorRef>();
        for (var i = 0; i < 3; i++)
        {
            monitors.Add(new MonitorRef(Guid.Parse(teamId), Guid.Parse((await client.CreateMonitorAsync(teamId)).Id("monitorId"))));
        }

        // Resolved 31 days ago, resolved 29 days ago, and open for 40 days.
        await RecordAsync(monitors[0], now.AddDays(-40), MonitorStatus.Up);
        await RecordAsync(monitors[0], now.AddDays(-39), MonitorStatus.Down);
        await RecordAsync(monitors[0], now.AddDays(-31), MonitorStatus.Up);
        await RecordAsync(monitors[1], now.AddDays(-39), MonitorStatus.Down);
        await RecordAsync(monitors[1], now.AddDays(-29), MonitorStatus.Up);
        await RecordAsync(monitors[2], now.AddDays(-40), MonitorStatus.Down);

        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<YuzuyDbContext>();
        var bucketMonitor = monitors[0];
        db.MonitorHourlyStats.AddRange(new[] { 32, 30 }.Select(days => new MonitorHourlyStat
        {
            TeamId = bucketMonitor.TeamId,
            MonitorId = bucketMonitor.MonitorId,
            BucketStartUtc = MonitorHourlyStat.TruncateToHour(now.AddDays(-days)),
            TotalChecks = 1
        }));
        await db.SaveChangesAsync();

        var summary = await scope.ServiceProvider.GetRequiredService<MonitorStatsRollupService>().RollupAndPruneAsync();

        Assert.True(summary.SnapshotsCleared >= 2);
        Assert.True(summary.BucketsPruned >= 1);
        var bucket = Assert.Single(await db.MonitorHourlyStats.AsNoTracking()
            .Where(s => s.MonitorId == bucketMonitor.MonitorId).ToListAsync());
        Assert.Equal(MonitorHourlyStat.TruncateToHour(now.AddDays(-30)), bucket.BucketStartUtc);

        var old = await DetailAsync(monitors[0]);
        Assert.Equal("resolved", old.Id("status"));
        Assert.Equal("full error", old.Id("errorSummary"));
        Assert.Equal(JsonValueKind.Null, old.GetProperty("lastOkSnapshot").ValueKind);
        Assert.Equal(JsonValueKind.Null, old.GetProperty("failureSnapshot").ValueKind);
        Assert.Equal("body", (await DetailAsync(monitors[1])).GetProperty("failureSnapshot").Id("body"));
        Assert.Equal("body", (await DetailAsync(monitors[2])).GetProperty("failureSnapshot").Id("body"));

        async Task<JsonElement> DetailAsync(MonitorRef monitor)
        {
            var list = await client.GetAsync($"/api/teams/{teamId}/incidents?monitorId={monitor.MonitorId}", HttpStatusCode.OK);
            var id = Assert.Single(list.GetProperty("incidents").EnumerateArray()).Id("incidentId");
            return await client.GetAsync($"/api/teams/{teamId}/incidents/{id}", HttpStatusCode.OK);
        }
    }

    [Fact]
    public async Task LongError_IsShortInTheCheckAndFullInTheIncident()
    {
        var error = new string('e', 500);
        var runner = new FakeCheckRunner { Next = new CheckOutcome { Error = error, TotalMs = 10 } };
        await using var factory = WithTestDoubles(runner, new RecordingPushSender());
        using var client = YuzuyApiFixture.CreateClientForUser(factory, "oid-long-error", "long-error@getyuzuy.com", "Long Error");
        var teamId = await client.CreateTeamAsync();
        var monitorId = (await client.CreateMonitorAsync(teamId)).Id("monitorId");

        var check = await client.PostAsync($"/api/teams/{teamId}/monitors/{monitorId}/check-now", null, HttpStatusCode.OK);

        Assert.Equal(new string('e', AssertionEvaluator.MaxCheckSummaryLength - 1) + "…", check.Id("errorSummary"));
        var list = await client.GetAsync($"/api/teams/{teamId}/incidents", HttpStatusCode.OK);
        Assert.Equal(error, Assert.Single(list.GetProperty("incidents").EnumerateArray()).Id("errorSummary"));
    }

    private async Task RecordAsync(MonitorRef monitor, DateTimeOffset at, MonitorStatus status)
    {
        using var scope = fixture.Factory.Services.CreateScope();
        var recorded = await scope.ServiceProvider.GetRequiredService<ICheckStore>().TryRecordAsync(
            new CheckResult { TeamId = monitor.TeamId, MonitorId = monitor.MonitorId, ExecutedAtUtc = at, Status = status, TotalMs = 1 },
            new CheckOutcome { HttpStatusCode = status == MonitorStatus.Up ? 200 : 503, TotalMs = 1, ResponseBody = "body" },
            status == MonitorStatus.Up ? null : "full error",
            null,
            null,
            null,
            CancellationToken.None);
        Assert.True(recorded.Recorded);
    }

    [Fact]
    public async Task Alerts_RespectQuietHours_PruneStaleTokens_AndDeduplicateSslExpiryAlerts()
    {
        // Fixed time: 2026-12-01 22:30 UTC -> 22:30 UTC (awake), 23:30 Europe/Madrid (in quiet hours [23:00, 07:30))
        var fixedNow = new DateTimeOffset(2026, 12, 1, 22, 30, 0, TimeSpan.Zero);
        var runner = new FakeCheckRunner();
        var push = new RecordingPushSender(token => token == "stale-token" ? PushSendStatus.InvalidToken : PushSendStatus.Sent);

        await using var factory = WithTestDoubles(runner, push, new FixedTimeProvider(fixedNow));
        using var awakeUser = YuzuyApiFixture.CreateClientForUser(factory, "oid-alert-awake", "awake@getyuzuy.com", "Awake User");
        using var quietUser = YuzuyApiFixture.CreateClientForUser(factory, "oid-alert-quiet", "quiet@getyuzuy.com", "Quiet User");

        var teamId = await awakeUser.CreateTeamAsync();
        await quietUser.GetAsync("/api/me", HttpStatusCode.OK);
        var invite = await awakeUser.PostAsync($"/api/teams/{teamId}/invitations", new { email = "quiet@getyuzuy.com" }, HttpStatusCode.Created);
        await quietUser.PostAsync($"/api/invitations/{invite.Id("invitationId")}/accept", null, HttpStatusCode.OK);

        await awakeUser.PatchAsync("/api/me", new { timeZone = "UTC", quietHoursStart = "23:00", quietHoursEnd = "07:30" }, HttpStatusCode.OK);
        await quietUser.PatchAsync("/api/me", new { timeZone = "Europe/Madrid", quietHoursStart = "23:00", quietHoursEnd = "07:30" }, HttpStatusCode.OK);

        var awakeValidInstall = Guid.NewGuid();
        var awakeStaleInstall = Guid.NewGuid();
        var quietInstall = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await awakeUser.PutAsJsonAsync($"/api/me/devices/{awakeValidInstall}", new { platform = "android", pushToken = "valid-token" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await awakeUser.PutAsJsonAsync($"/api/me/devices/{awakeStaleInstall}", new { platform = "ios", pushToken = "stale-token" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await quietUser.PutAsJsonAsync($"/api/me/devices/{quietInstall}", new { platform = "android", pushToken = "quiet-token" })).StatusCode);

        var monitorId = (await awakeUser.CreateMonitorAsync(teamId, ApiTestExtensions.MonitorBody("TLS API", "https://tls.example.com/"))).Id("monitorId");
        var checkNowUrl = $"/api/teams/{teamId}/monitors/{monitorId}/check-now";

        // Cert expires in 10 days -> crosses 14-day threshold, sends ssl_expiring once to awake user's devices, skips quiet user, prunes stale-token
        var certExpiry = fixedNow.AddDays(10).AddHours(2);
        runner.Next = new CheckOutcome { HttpStatusCode = 200, TotalMs = 50, SslExpiresAtUtc = certExpiry, SslIssuer = "CN=Test" };
        await awakeUser.PostAsync(checkNowUrl, null, HttpStatusCode.OK);

        Assert.Equal(2, push.Sent.Count);
        Assert.DoesNotContain(push.Sent, s => s.Token == "quiet-token");
        Assert.All(push.Sent, s =>
        {
            Assert.Equal("ssl_expiring", s.Message.Data["type"]);
            Assert.False(s.Message.Data.ContainsKey("incidentId"));
        });

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<YuzuyDbContext>();
            Assert.False(await db.Devices.AnyAsync(d => d.InstallationId == awakeStaleInstall));
            Assert.True(await db.Devices.AnyAsync(d => d.InstallationId == awakeValidInstall));
            Assert.True(await db.Devices.AnyAsync(d => d.InstallationId == quietInstall));
        }

        // Second check with same cert still in 14-day bucket -> no spam!
        push.Sent.Clear();
        await awakeUser.PostAsync(checkNowUrl, null, HttpStatusCode.OK);
        Assert.Empty(push.Sent);
    }

    private WebApplicationFactory<Program> WithTestDoubles(
        FakeCheckRunner runner,
        IPushNotificationSender pushSender,
        TimeProvider? clock = null) =>
        fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.AddSingleton<ICheckRunner>(runner);
            s.AddSingleton(pushSender);
            if (clock is not null)
            {
                s.AddSingleton(clock);
            }
        }));

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class RecordingPushSender(Func<string, PushSendStatus>? behavior = null) : IPushNotificationSender
    {
        public List<(string Token, string Platform, PushNotificationMessage Message)> Sent { get; } = [];

        public Task<PushSendStatus> SendAsync(
            string pushToken,
            string platform,
            PushNotificationMessage message,
            CancellationToken ct)
        {
            // Notifications are sent in parallel.
            lock (Sent)
            {
                Sent.Add((pushToken, platform, message));
            }

            return Task.FromResult(behavior?.Invoke(pushToken) ?? PushSendStatus.Sent);
        }
    }
}
