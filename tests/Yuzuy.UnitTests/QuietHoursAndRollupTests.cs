using Microsoft.Extensions.Logging.Abstractions;
using Yuzuy.Application.Alerts;
using Yuzuy.Application.Stats;
using Yuzuy.Domain.Monitors;

namespace Yuzuy.UnitTests;

public sealed class QuietHoursAndRollupTests
{
    [Theory]
    // Null or disabled quiet hours
    [InlineData("2026-12-01T12:00:00Z", "UTC", null, null, false)]
    [InlineData("2026-12-01T12:00:00Z", "UTC", "23:00", null, false)]
    [InlineData("2026-12-01T12:00:00Z", "UTC", "10:00", "10:00", false)]
    // Same-day range [09:00, 17:00) in UTC
    [InlineData("2026-12-01T08:59:00Z", "UTC", "09:00", "17:00", false)]
    [InlineData("2026-12-01T09:00:00Z", "UTC", "09:00", "17:00", true)]
    [InlineData("2026-12-01T16:59:00Z", "UTC", "09:00", "17:00", true)]
    [InlineData("2026-12-01T17:00:00Z", "UTC", "09:00", "17:00", false)]
    // Overnight range [23:00, 07:30) in UTC
    [InlineData("2026-12-01T22:59:00Z", "UTC", "23:00", "07:30", false)]
    [InlineData("2026-12-01T23:00:00Z", "UTC", "23:00", "07:30", true)]
    [InlineData("2026-12-02T03:15:00Z", "UTC", "23:00", "07:30", true)]
    [InlineData("2026-12-02T07:29:00Z", "UTC", "23:00", "07:30", true)]
    [InlineData("2026-12-02T07:30:00Z", "UTC", "23:00", "07:30", false)]
    // Europe/Madrid (UTC+1 in December): 22:30 UTC is 23:30 local -> inside [23:00, 07:30)
    [InlineData("2026-12-01T22:30:00Z", "Europe/Madrid", "23:00", "07:30", true)]
    // Europe/Madrid (UTC+1 in December): 06:30 UTC is 07:30 local -> exclusive end -> false
    [InlineData("2026-12-02T06:30:00Z", "Europe/Madrid", "23:00", "07:30", false)]
    // America/New_York (UTC-5 in December): 04:00 UTC is 23:00 local -> inside [23:00, 07:30)
    [InlineData("2026-12-02T04:00:00Z", "America/New_York", "23:00", "07:30", true)]
    [InlineData("2026-12-02T03:59:00Z", "America/New_York", "23:00", "07:30", false)]
    public void QuietHoursEvaluator_EvaluatesWindowsAndTimeZones(
        string utcIso,
        string timeZone,
        string? start,
        string? end,
        bool expected)
    {
        var utcNow = DateTimeOffset.Parse(utcIso);

        var actual = QuietHoursEvaluator.IsInQuietHours(utcNow, timeZone, start, end);

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void ComputeBucket_CalculatesCountsUptimeAvgP95AndMax()
    {
        var monitorId = Guid.NewGuid();
        var teamId = Guid.NewGuid();
        var bucketStart = new DateTimeOffset(2026, 12, 1, 13, 0, 0, TimeSpan.Zero);

        // 60 checks: 59 up, 1 degraded -> uptimePercent = 98.33
        // Latencies: 100, 101, ..., 159 (sorted: index 56 is 156 = ceil(0.95*60)-1 = 57-1 = 56)
        var checks = Enumerable.Range(0, 60)
            .Select(i => new CheckResult
            {
                MonitorId = monitorId,
                TeamId = teamId,
                ExecutedAtUtc = bucketStart.AddMinutes(i),
                Status = i == 59 ? MonitorStatus.Degraded : MonitorStatus.Up,
                TotalMs = 100 + i
            })
            .ToList();

        var stat = MonitorStatsRollupService.ComputeBucket(monitorId, teamId, bucketStart, checks);

        Assert.Equal(60, stat.TotalChecks);
        Assert.Equal(59, stat.UpChecks);
        Assert.Equal(1, stat.DegradedChecks);
        Assert.Equal(0, stat.DownChecks);
        Assert.Equal(98.33, stat.UptimePercent);
        Assert.Equal(130, stat.AvgTotalMs); // avg of 100..159 = 129.5 -> rounds to 130
        Assert.Equal(156, stat.P95TotalMs);
        Assert.Equal(159, stat.MaxTotalMs);
    }

    [Fact]
    public void ComputeBuckets_GroupsChecksByMonitorAndHour()
    {
        var teamId = Guid.NewGuid();
        var monitor1 = Guid.NewGuid();
        var monitor2 = Guid.NewGuid();
        var h1 = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        var h2 = new DateTimeOffset(2026, 12, 1, 11, 0, 0, TimeSpan.Zero);

        var checks = new[]
        {
            new CheckResult { MonitorId = monitor1, TeamId = teamId, ExecutedAtUtc = h1.AddMinutes(5), Status = MonitorStatus.Up, TotalMs = 50 },
            new CheckResult { MonitorId = monitor1, TeamId = teamId, ExecutedAtUtc = h1.AddMinutes(45), Status = MonitorStatus.Down, TotalMs = 250 },
            new CheckResult { MonitorId = monitor1, TeamId = teamId, ExecutedAtUtc = h2.AddMinutes(10), Status = MonitorStatus.Up, TotalMs = 80 },
            new CheckResult { MonitorId = monitor2, TeamId = teamId, ExecutedAtUtc = h1.AddMinutes(20), Status = MonitorStatus.Degraded, TotalMs = 600 }
        };

        var buckets = MonitorStatsRollupService.ComputeBuckets(checks);

        Assert.Equal(3, buckets.Count);
        var m1h1 = Assert.Single(buckets, b => b.MonitorId == monitor1 && b.BucketStartUtc == h1);
        Assert.Equal(2, m1h1.TotalChecks);
        Assert.Equal(1, m1h1.UpChecks);
        Assert.Equal(1, m1h1.DownChecks);
        Assert.Equal(50.0, m1h1.UptimePercent);
        Assert.Equal(150, m1h1.AvgTotalMs);
        Assert.Equal(250, m1h1.P95TotalMs);
        Assert.Equal(250, m1h1.MaxTotalMs);
    }

    [Fact]
    public async Task AlertDispatcher_RespectsQuietHours_BuildsExactDataPayload_AndPrunesInvalidTokens()
    {
        var teamId = Guid.NewGuid();
        var monitorId = Guid.NewGuid();
        var incidentId = Guid.NewGuid();
        var activeDevice = new RecipientDevice(Guid.NewGuid(), "android", "valid-token");
        var staleDevice = new RecipientDevice(Guid.NewGuid(), "ios", "stale-token");
        var quietDevice = new RecipientDevice(Guid.NewGuid(), "android", "quiet-token");

        var repo = new InMemoryRecipientRepo(
        [
            new TeamAlertRecipient(Guid.NewGuid(), "UTC", null, "23:00", "07:00", [activeDevice, staleDevice]),
            new TeamAlertRecipient(Guid.NewGuid(), "Europe/Madrid", "es", "23:00", "07:00", [quietDevice])
        ]);
        var sender = new RecordingPushSender(token => token == "stale-token" ? PushSendStatus.InvalidToken : PushSendStatus.Sent);
        // 22:30 UTC -> 22:30 UTC (awake), 23:30 Europe/Madrid (quiet!)
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 1, 22, 30, 0, TimeSpan.Zero));

        var dispatcher = new AlertDispatcher(repo, sender, clock, NullLogger<AlertDispatcher>.Instance);

        await dispatcher.DispatchAsync(
            new AlertEvent(AlertEventType.IncidentOpened, teamId, monitorId, "Checkout API", incidentId, MonitorStatus.Down, "HTTP 503"),
            CancellationToken.None);

        Assert.Equal(2, sender.Sent.Count);
        Assert.DoesNotContain(sender.Sent, s => s.Token == "quiet-token");

        var sentMessage = sender.Sent[0].Message;
        Assert.Equal("incident_opened", sentMessage.Data["type"]);
        Assert.Equal(teamId.ToString(), sentMessage.Data["teamId"]);
        Assert.Equal(monitorId.ToString(), sentMessage.Data["monitorId"]);
        Assert.Equal(incidentId.ToString(), sentMessage.Data["incidentId"]);

        Assert.Equal([staleDevice.InstallationId], repo.DeletedInstallations);
    }

    [Fact]
    public void BuildMessage_SslExpiring_OmitsIncidentId()
    {
        var teamId = Guid.NewGuid();
        var monitorId = Guid.NewGuid();

        var msg = AlertDispatcher.BuildMessage(
            new AlertEvent(AlertEventType.SslExpiring, teamId, monitorId, "Payments API", SslDaysRemaining: 7),
            "en");

        Assert.Equal("ssl_expiring", msg.Data["type"]);
        Assert.Equal(teamId.ToString(), msg.Data["teamId"]);
        Assert.Equal(monitorId.ToString(), msg.Data["monitorId"]);
        Assert.False(msg.Data.ContainsKey("incidentId"));
    }

    [Fact]
    public async Task AlertDispatcher_WritesEachRecipientsLanguage_AndEnglishWhenUnset()
    {
        var english = new RecipientDevice(Guid.NewGuid(), "android", "en-token");
        var spanish = new RecipientDevice(Guid.NewGuid(), "android", "es-token");
        var unset = new RecipientDevice(Guid.NewGuid(), "ios", "unset-token");
        var repo = new InMemoryRecipientRepo(
        [
            new TeamAlertRecipient(Guid.NewGuid(), null, "en", null, null, [english]),
            new TeamAlertRecipient(Guid.NewGuid(), null, "es", null, null, [spanish]),
            new TeamAlertRecipient(Guid.NewGuid(), null, null, null, null, [unset])
        ]);
        var sender = new RecordingPushSender(_ => PushSendStatus.Sent);
        var dispatcher = new AlertDispatcher(
            repo,
            sender,
            new FixedTimeProvider(DateTimeOffset.UnixEpoch),
            NullLogger<AlertDispatcher>.Instance);

        await dispatcher.DispatchAsync(
            new AlertEvent(AlertEventType.IncidentResolved, Guid.NewGuid(), Guid.NewGuid(), "Checkout API", Guid.NewGuid()),
            CancellationToken.None);

        var byToken = sender.Sent.ToDictionary(s => s.Token, s => s.Message);
        Assert.Equal("Incident resolved: Checkout API", byToken["en-token"].Title);
        Assert.Equal("The monitor is responding correctly again.", byToken["en-token"].Body);
        Assert.Equal("Incidente resuelto: Checkout API", byToken["es-token"].Title);
        Assert.Equal("Incident resolved: Checkout API", byToken["unset-token"].Title);
    }

    [Fact]
    public async Task AlertDispatcher_SlowDeliveries_StopAtTheTimeLimitAndKeepWhatIsKnown()
    {
        var devices = Enumerable.Range(0, 30)
            .Select(i => new RecipientDevice(Guid.NewGuid(), "android", i == 0 ? "stale" : "slow"))
            .ToList();
        var repo = new InMemoryRecipientRepo([new TeamAlertRecipient(Guid.NewGuid(), null, "en", null, null, devices)]);
        var dispatcher = new AlertDispatcher(
            repo, new HangingPushSender(), new HurriedTimeProvider(), NullLogger<AlertDispatcher>.Instance);

        await dispatcher.DispatchAsync(
                new AlertEvent(AlertEventType.IncidentResolved, Guid.NewGuid(), Guid.NewGuid(), "API", Guid.NewGuid()),
                CancellationToken.None)
            .WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal([devices[0].InstallationId], repo.DeletedInstallations);
    }

    /// <summary>Timers fire a hundred times sooner.</summary>
    private sealed class HurriedTimeProvider : TimeProvider
    {
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
            base.CreateTimer(callback, state, dueTime > TimeSpan.Zero ? dueTime / 100 : dueTime, period);
    }

    private sealed class HangingPushSender : IPushNotificationSender
    {
        public async Task<PushSendStatus> SendAsync(
            string pushToken, string platform, PushNotificationMessage message, CancellationToken ct)
        {
            if (pushToken != "stale")
            {
                await Task.Delay(Timeout.Infinite, ct);
            }

            return PushSendStatus.InvalidToken;
        }
    }

    [Theory]
    [InlineData("en", -1, "The SSL certificate has expired or expires today.")]
    [InlineData("en", 1, "The SSL certificate expires in 1 day.")]
    [InlineData("en", 7, "The SSL certificate expires in 7 days.")]
    [InlineData("es", 0, "El certificado SSL ha caducado o caduca hoy.")]
    [InlineData("es", 1, "El certificado SSL caduca en 1 día.")]
    [InlineData("es", 14, "El certificado SSL caduca en 14 días.")]
    [InlineData("fr", 14, "The SSL certificate expires in 14 days.")]
    public void BuildMessage_SslExpiring_IsTranslated(string language, int days, string body)
    {
        var msg = AlertDispatcher.BuildMessage(
            new AlertEvent(AlertEventType.SslExpiring, Guid.NewGuid(), Guid.NewGuid(), "Payments API", SslDaysRemaining: days),
            language);

        Assert.Equal(body, msg.Body);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class InMemoryRecipientRepo(IReadOnlyList<TeamAlertRecipient> recipients) : IAlertRecipientRepository
    {
        public List<Guid> DeletedInstallations { get; } = [];

        public Task<IReadOnlyList<TeamAlertRecipient>> GetTeamRecipientsAsync(Guid teamId, CancellationToken ct) =>
            Task.FromResult(recipients);

        public Task DeleteDevicesAsync(IReadOnlyCollection<Guid> installationIds, CancellationToken ct)
        {
            DeletedInstallations.AddRange(installationIds);
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingPushSender(Func<string, PushSendStatus> behavior) : IPushNotificationSender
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

            return Task.FromResult(behavior(pushToken));
        }
    }
}
