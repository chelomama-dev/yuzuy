using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using Yuzuy.Application.Alerts.Email;
using Yuzuy.Infrastructure.Security;

namespace Yuzuy.UnitTests.Notifications;

public sealed class EmailAlertTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);
    private readonly DataProtectionUnsubscribeTokens _tokens = new(new EphemeralDataProtectionProvider());

    [Fact]
    public void UnsubscribeToken_RoundTripsAndIsUrlSafe()
    {
        var userId = Guid.NewGuid();
        var token = _tokens.Create(userId);

        Assert.Equal(token, Uri.EscapeDataString(token));
        Assert.True(_tokens.TryRead(token, out var read));
        Assert.Equal(userId, read);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-token")]
    public void UnsubscribeToken_RejectsGarbage(string? token) => Assert.False(_tokens.TryRead(token, out _));

    [Fact]
    public void UnsubscribeToken_FromAnotherPurposeOrKeyRing_IsRejected()
    {
        var provider = new EphemeralDataProtectionProvider();
        var tokens = new DataProtectionUnsubscribeTokens(provider);
        var secretCiphertext = new DataProtectionSecretProtector(provider).Protect(Guid.NewGuid().ToString("N"));

        Assert.False(tokens.TryRead(secretCiphertext, out _));
        Assert.False(tokens.TryRead(_tokens.Create(Guid.NewGuid()), out _));
    }

    [Fact]
    public void Composer_WritesSpanishEmailWithLinksAndOneClickHeaders_AndNoSecrets()
    {
        var email = Claimed(errorSummary: "Status 500 (esperado 200) <script>");
        var composed = Composer().Compose(email);

        Assert.Equal("ada@example.com", composed.To);
        Assert.Equal("Monitor caído: API Pagos", composed.Subject);
        Assert.Contains("09/12/2026 11:00 (Europe/Madrid)", composed.PlainText);
        Assert.Contains($"https://app.example.com/incidents/{email.IncidentId}?teamId={email.TeamId}", composed.PlainText);
        Assert.Contains("https://app.example.com/baja?token=", composed.PlainText);
        Assert.Contains("&lt;script&gt;", composed.Html);
        Assert.DoesNotContain("<script>", composed.Html);
        Assert.StartsWith("<https://api.example.com/api/email/unsubscribe?token=", composed.Headers["List-Unsubscribe"]);
        Assert.Equal("List-Unsubscribe=One-Click", composed.Headers["List-Unsubscribe-Post"]);
    }

    [Fact]
    public void Composer_WritesEnglishEmail_InUtcWhenNoTimeZone()
    {
        var email = Claimed(language: null, timeZone: null);
        var composed = Composer().Compose(email);

        Assert.Equal("Monitor down: API Pagos", composed.Subject);
        Assert.Contains("Date: 2026-12-09 10:00 (UTC)", composed.PlainText);
        Assert.Contains("View in Yuzuy: https://app.example.com/incidents/", composed.PlainText);
        Assert.Contains("Stop getting alert emails: https://app.example.com/baja?token=", composed.PlainText);
        Assert.Contains("<html lang=\"en\">", composed.Html);
        Assert.DoesNotContain("Recibes", composed.Html);
    }

    [Fact]
    public void Composer_SslAlertLinksToTheMonitor()
    {
        var email = Claimed(alertType: "ssl_expiring", incidentId: null, sslDays: 7);
        var composed = Composer().Compose(email);

        Assert.Equal("Certificado SSL próximo a caducar: API Pagos", composed.Subject);
        Assert.Contains($"/monitors/{email.MonitorId}?teamId={email.TeamId}", composed.PlainText);
        Assert.Contains("caduca en 7 días", composed.PlainText);
    }

    [Fact]
    public async Task Processor_SendsWantedEmails_AndDropsUnwantedOnes()
    {
        var wanted = Claimed();
        var optedOut = Claimed() with { RecipientWantsEmail = false };
        var leftTeam = Claimed() with { RecipientIsMember = false };
        var outbox = new FakeOutbox(wanted, optedOut, leftTeam);
        var sender = new FakeSender(_ => EmailSendResult.Sent);

        var result = await Processor(outbox, sender).ProcessBatchAsync(CancellationToken.None);

        Assert.Equal(new EmailBatchResult(3, 1, null), result);
        Assert.Equal([wanted.Id, optedOut.Id, leftTeam.Id], outbox.Removed);
        Assert.Single(sender.Sent);
        Assert.Equal(Now - EmailOutboxProcessor.MaxAge, outbox.RemovedCreatedBefore);
    }

    [Fact]
    public async Task Processor_OnRateLimit_HandsBackTheRestOfTheBatchUntilRetryAfter()
    {
        var first = Claimed();
        var second = Claimed();
        var third = Claimed();
        var outbox = new FakeOutbox(first, second, third);
        var calls = 0;
        var sender = new FakeSender(_ => ++calls == 1 ? EmailSendResult.Sent : EmailSendResult.RateLimited(TimeSpan.FromMinutes(10)));

        var result = await Processor(outbox, sender).ProcessBatchAsync(CancellationToken.None);

        Assert.Equal(1, result.Sent);
        Assert.Equal(TimeSpan.FromMinutes(10), result.RateLimitedFor);
        Assert.Equal([first.Id], outbox.Removed);
        Assert.Equal(
            [(second.Id, 0, Now.AddSeconds(5).AddMinutes(10)), (third.Id, 0, Now.AddSeconds(5).AddMinutes(10))],
            outbox.Retried);
    }

    [Fact]
    public async Task Processor_RetriesFailuresWithBackoff_AndGivesUpAfterMaxAttempts()
    {
        var fresh = Claimed();
        var lastChance = Claimed() with { Attempts = EmailOutboxProcessor.MaxAttempts - 1 };
        var rejected = Claimed();
        var outbox = new FakeOutbox(fresh, lastChance, rejected);
        var sender = new FakeSender(e => e.To == "rejected" ? EmailSendResult.Rejected : EmailSendResult.Failed);
        outbox.Items[2] = rejected with { RecipientEmail = "rejected" };

        await Processor(outbox, sender).ProcessBatchAsync(CancellationToken.None);

        Assert.Equal([(fresh.Id, 1, Now.AddMinutes(1))], outbox.Retried);
        Assert.Equal([lastChance.Id, rejected.Id], outbox.Removed);
    }

    [Fact]
    public async Task Processor_OnlyTouchesRowsUnderItsOwnLease()
    {
        var outbox = new FakeOutbox(Claimed(), Claimed() with { RecipientWantsEmail = false });

        await Processor(outbox, new FakeSender(_ => EmailSendResult.Sent)).ProcessBatchAsync(CancellationToken.None);

        Assert.All(outbox.Leases, lease => Assert.Equal(Now + EmailOutboxProcessor.Lease, lease));
    }

    [Fact]
    public async Task Processor_HandsBackTheRestBeforeItsLeaseRunsOut()
    {
        var clock = new InstantTimeProvider(Now);
        var items = Enumerable.Range(0, EmailOutboxProcessor.BatchSize).Select(_ => Claimed()).ToArray();
        var outbox = new FakeOutbox(items);
        // Every send takes 30 s (the client timeout), so the batch can't finish inside the lease.
        var sender = new FakeSender(_ =>
        {
            clock.Advance(TimeSpan.FromSeconds(30));
            return EmailSendResult.Sent;
        });

        var result = await Processor(outbox, sender, clock).ProcessBatchAsync(CancellationToken.None);

        Assert.InRange(result.Sent, 1, items.Length - 1);
        Assert.Equal(items.Length - result.Sent, outbox.Retried.Count);
        Assert.All(outbox.Retried, r => Assert.Equal(0, r.Attempts));
        Assert.True(
            clock.GetUtcNow() < Now + EmailOutboxProcessor.Lease,
            "It must stop sending before the lease ends.");
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(4, 8)]
    public void Backoff_Doubles(int attempts, int minutes) =>
        Assert.Equal(TimeSpan.FromMinutes(minutes), EmailOutboxProcessor.Backoff(attempts));

    private EmailAlertComposer Composer() => new(
        new EmailOptions { WebAppBaseUrl = "https://app.example.com/", ApiBaseUrl = "https://api.example.com" },
        _tokens);

    private EmailOutboxProcessor Processor(FakeOutbox outbox, FakeSender sender, InstantTimeProvider? clock = null) =>
        new(outbox, sender, Composer(), clock ?? new InstantTimeProvider(Now), NullLogger<EmailOutboxProcessor>.Instance);

    private static ClaimedEmail Claimed(
        string alertType = "incident_opened",
        Guid? incidentId = default,
        string? errorSummary = "Status 500 (esperado 200)",
        int? sslDays = null,
        string? language = "es",
        string? timeZone = "Europe/Madrid") => new(
        Guid.NewGuid(),
        Guid.NewGuid(),
        Guid.NewGuid(),
        Guid.NewGuid(),
        alertType == "ssl_expiring" ? incidentId : incidentId ?? Guid.NewGuid(),
        alertType,
        "API Pagos",
        "Down",
        errorSummary,
        sslDays,
        Now,
        0,
        "ada@example.com",
        timeZone,
        language,
        true,
        true);

    private sealed class FakeOutbox(params ClaimedEmail[] items) : IEmailOutbox
    {
        public List<ClaimedEmail> Items { get; } = [.. items];
        public List<Guid> Removed { get; } = [];
        public List<(Guid Id, int Attempts, DateTimeOffset NextAttemptAtUtc)> Retried { get; } = [];
        public DateTimeOffset? RemovedCreatedBefore { get; private set; }

        public Task<IReadOnlyList<ClaimedEmail>> ClaimDueAsync(int max, DateTimeOffset nowUtc, DateTimeOffset leaseUntilUtc, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ClaimedEmail>>(Items.Take(max).ToList());

        public List<DateTimeOffset> Leases { get; } = [];

        public Task RemoveAsync(Guid id, DateTimeOffset leaseUntilUtc, CancellationToken ct)
        {
            Leases.Add(leaseUntilUtc);
            Removed.Add(id);
            return Task.CompletedTask;
        }

        public Task RetryLaterAsync(
            Guid id,
            int attempts,
            DateTimeOffset nextAttemptAtUtc,
            DateTimeOffset leaseUntilUtc,
            CancellationToken ct)
        {
            Leases.Add(leaseUntilUtc);
            Retried.Add((id, attempts, nextAttemptAtUtc));
            return Task.CompletedTask;
        }

        public Task<int> RemoveCreatedBeforeAsync(DateTimeOffset createdBeforeUtc, CancellationToken ct)
        {
            RemovedCreatedBefore = createdBeforeUtc;
            return Task.FromResult(0);
        }
    }

    private sealed class FakeSender(Func<OutgoingEmail, EmailSendResult> behavior) : IEmailSender
    {
        public List<OutgoingEmail> Sent { get; } = [];

        public Task<EmailSendResult> SendAsync(OutgoingEmail email, CancellationToken ct)
        {
            var result = behavior(email);
            if (result.Status == EmailSendStatus.Sent)
            {
                Sent.Add(email);
            }

            return Task.FromResult(result);
        }
    }
}

/// <summary>A manual clock starting at <paramref name="now"/>; pacing doesn't slow tests.</summary>
internal sealed class InstantTimeProvider(DateTimeOffset now) : TimeProvider
{
    private DateTimeOffset _now = now;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;

    /// <summary>Delays finish at once but move the clock forward, as if the time had passed.</summary>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        if (dueTime != Timeout.InfiniteTimeSpan)
        {
            Advance(dueTime);
        }

        return new InstantTimer(callback, state, dueTime);
    }

    private sealed class InstantTimer : ITimer
    {
        public InstantTimer(TimerCallback callback, object? state, TimeSpan dueTime)
        {
            if (dueTime != Timeout.InfiniteTimeSpan)
            {
                ThreadPool.QueueUserWorkItem(_ => callback(state));
            }
        }

        public bool Change(TimeSpan dueTime, TimeSpan period) => true;

        public void Dispose()
        {
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
