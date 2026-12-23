using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Yuzuy.Application.Checks;
using Yuzuy.Application.Common;
using Yuzuy.Domain.Monitors;
using Yuzuy.Infrastructure.Persistence;
using Yuzuy.Worker;

namespace Yuzuy.Api.Tests;

[Collection(ApiTestCollection.Name)]
public sealed class SchedulerIntegrationTests(YuzuyApiFixture fixture) : IAsyncLifetime
{
    private static readonly CheckOutcome Failure = new() { Error = "The connection failed (ConnectionRefused)." };

    private readonly FakeCheckRunner _runner = new();
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;
    private string _teamId = null!;

    public async Task InitializeAsync()
    {
        _factory = fixture.Factory.WithWebHostBuilder(b =>
            b.ConfigureTestServices(s => s.AddSingleton<ICheckRunner>(_runner)));
        // A new user per test: each one creates teams, and a user can only be in five.
        var id = Guid.NewGuid().ToString("N");
        _client = YuzuyApiFixture.CreateClientForUser(_factory, $"oid-{id}", $"{id}@getyuzuy.com", "Scheduler");
        _teamId = await _client.CreateTeamAsync();

        // Claims are global, so start from a clean table (the collection runs its tests one at a time).
        await WithDbAsync(db => db.Monitors.ExecuteDeleteAsync());
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task ClaimDue_TakesOnlyDueUnpausedUnleasedMonitors()
    {
        var now = DateTimeOffset.UtcNow;
        var due = await CreateAsync("due");
        var leased = await CreateAsync("leased");
        var expired = await CreateAsync("expired lease");
        var future = await CreateAsync("future");
        var paused = await CreateAsync("paused");
        await SetAsync(due, next: now.AddMinutes(-1));
        await SetAsync(leased, next: now.AddMinutes(-1), lockedUntil: now.AddMinutes(1));
        await SetAsync(expired, next: now.AddMinutes(-2), lockedUntil: now.AddMinutes(-1));
        await SetAsync(future, next: now.AddMinutes(1));
        await SetAsync(paused, next: now.AddMinutes(-1));
        await _client.PatchAsync(Url(paused), new { isPaused = true }, HttpStatusCode.OK);

        var first = await ClaimAsync(10, now);
        var second = await ClaimAsync(10, now);
        var afterLease = await ClaimAsync(10, now.AddMinutes(4));

        Assert.Equal(new HashSet<MonitorRef> { expired, due }, first.ToHashSet());
        Assert.Empty(second);
        Assert.Equal(4, afterLease.Count); // everything but the paused one
    }

    [Fact]
    public async Task ClaimDue_RespectsMax_OldestFirst()
    {
        var now = DateTimeOffset.UtcNow;
        var newer = await CreateAsync("newer");
        var older = await CreateAsync("older");
        await SetAsync(newer, next: now.AddMinutes(-1));
        await SetAsync(older, next: now.AddMinutes(-5));

        Assert.Equal(older, Assert.Single(await ClaimAsync(1, now)));
    }

    [Fact]
    public async Task ClaimDue_ConcurrentReplicas_NeverClaimTheSameMonitorTwice()
    {
        // Two teams, because a team holds at most 20 monitors (ADR 0006).
        var otherTeamId = await _client.CreateTeamAsync();
        for (var i = 0; i < 20; i++)
        {
            await CreateAsync($"m{i}");
            await CreateAsync($"o{i}", teamId: otherTeamId);
        }

        var now = DateTimeOffset.UtcNow.AddSeconds(1);
        async Task<List<Guid>> ReplicaAsync()
        {
            var mine = new List<Guid>();
            for (var round = 0; round < 10; round++)
            {
                mine.AddRange((await ClaimAsync(5, now)).Select(m => m.MonitorId));
            }

            return mine;
        }

        var claimed = (await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => ReplicaAsync()))).SelectMany(x => x).ToList();

        Assert.Equal(40, claimed.Count);
        Assert.Equal(40, claimed.Distinct().Count());
    }

    [Fact]
    public async Task RunScheduled_PersistsReschedulesAndReleasesTheLease()
    {
        var monitor = await CreateAsync("m");
        var before = DateTimeOffset.UtcNow;
        await ClaimAsync(10, before.AddSeconds(1));
        _runner.Next = new CheckOutcome { HttpStatusCode = 200, TotalMs = 7 };

        var result = await RunScheduledAsync(monitor);

        Assert.Equal(MonitorStatus.Up, result!.Status);
        Assert.True(result.Id > 0);
        var saved = await LoadAsync(monitor);
        Assert.Null(saved.LockedUntilUtc);
        Assert.InRange(saved.NextRunAtUtc, before.AddSeconds(300), DateTimeOffset.UtcNow.AddSeconds(300));
        Assert.Equal(7, saved.LastTotalMs);
    }

    [Fact]
    public async Task RunScheduled_FailureThatRecoversOnConfirmation_StaysUp()
    {
        var monitor = await CreateAsync("flaky");
        _runner.Sequence.Enqueue(Failure);
        _runner.Sequence.Enqueue(new CheckOutcome { HttpStatusCode = 200, TotalMs = 1 });

        var result = await RunScheduledAsync(monitor);

        Assert.Equal(MonitorStatus.Up, result!.Status);
        Assert.Equal(2, _runner.Urls.Count);
        Assert.Equal(1, await WithDbAsync(db => db.CheckResults.CountAsync(c => c.MonitorId == monitor.MonitorId)));
    }

    [Fact]
    public async Task RunScheduled_ConfirmedFailure_GoesDown_AndIsNotConfirmedAgainWhileDown()
    {
        var monitor = await CreateAsync("down");
        _runner.Next = Failure;

        Assert.Equal(MonitorStatus.Down, (await RunScheduledAsync(monitor))!.Status);
        Assert.Equal(2, _runner.Urls.Count);

        await RunScheduledAsync(monitor);
        Assert.Equal(3, _runner.Urls.Count);
    }

    [Fact]
    public async Task RunScheduled_BlockedTarget_IsNotRetried()
    {
        var monitor = await CreateAsync("ssrf");
        _runner.Next = new CheckOutcome { Error = "Blocked", IsBlocked = true };

        Assert.Equal(MonitorStatus.Down, (await RunScheduledAsync(monitor))!.Status);

        Assert.Single(_runner.Urls);
    }

    [Fact]
    public async Task RunScheduled_PausedDuringTheCheck_StaysPaused()
    {
        var monitor = await CreateAsync("pausing");
        _runner.During = () => _client.PatchAsync(Url(monitor), new { isPaused = true }, HttpStatusCode.OK);

        await RunScheduledAsync(monitor);

        Assert.Equal(MonitorStatus.Paused, (await LoadAsync(monitor)).Status);
    }

    [Fact]
    public async Task RunScheduled_DeletedDuringTheCheck_LeavesNothingBehind()
    {
        var monitor = await CreateAsync("deleting");
        _runner.During = () => _client.DeleteAsync(Url(monitor), HttpStatusCode.NoContent);

        Assert.Null(await RunScheduledAsync(monitor));

        Assert.Equal(0, await WithDbAsync(db => db.CheckResults.CountAsync(c => c.MonitorId == monitor.MonitorId)));
    }

    [Fact]
    public async Task RunScheduled_PausedAfterTheClaim_ReleasesTheLeaseWithoutRunning()
    {
        var monitor = await CreateAsync("paused late");
        await ClaimAsync(10, DateTimeOffset.UtcNow.AddSeconds(1));
        await _client.PatchAsync(Url(monitor), new { isPaused = true }, HttpStatusCode.OK);

        Assert.Null(await RunScheduledAsync(monitor));

        Assert.Empty(_runner.Urls);
        Assert.Null((await LoadAsync(monitor)).LockedUntilUtc);
    }

    [Fact]
    public async Task Check_UndecryptableSecrets_IsDownWithoutSendingTheRequest()
    {
        var monitor = await CreateAsync("tampered");
        await WithDbAsync(db => db.Monitors.Where(m => m.Id == monitor.MonitorId)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.EncryptedHeaders, "garbage")));

        var result = await RunScheduledAsync(monitor);

        Assert.Equal(MonitorStatus.Down, result!.Status);
        Assert.Contains("decrypted", result.ErrorSummary);
        Assert.Empty(_runner.Urls);
    }

    [Fact]
    public async Task NextDueAt_IsTheEarliestActiveMonitor_AndNullWhenAllArePaused()
    {
        var now = DateTimeOffset.UtcNow;
        Assert.Null(await NextDueAtAsync());

        var later = await CreateAsync("later");
        var sooner = await CreateAsync("sooner");
        await SetAsync(later, now.AddMinutes(10));
        await SetAsync(sooner, now.AddMinutes(2), lockedUntil: now.AddMinutes(3));

        var nextDueAt = await NextDueAtAsync();
        Assert.NotNull(nextDueAt);
        Assert.Equal(now.AddMinutes(2), nextDueAt.Value, TimeSpan.FromMilliseconds(10));

        await WithDbAsync(db => db.Monitors.ExecuteUpdateAsync(s => s.SetProperty(m => m.IsPaused, true)));
        Assert.Null(await NextDueAtAsync());
    }

    [Fact]
    public async Task Worker_RunsDueMonitors_AndSurvivesACrashingCheck()
    {
        var crashing = await CreateAsync("crashing", "https://crash.example.com/");
        var healthy = await CreateAsync("healthy", "https://ok.example.com/");
        _runner.ThrowsForUrl = "https://crash.example.com/";
        var logs = new ListLogger();

        using var worker = new CheckSchedulerWorker(
            _factory.Services.GetRequiredService<IServiceScopeFactory>(), TimeProvider.System, logs);
        await worker.StartAsync(CancellationToken.None);
        await WaitUntilAsync(async () =>
            (await LoadAsync(healthy)).LastCheckedAtUtc is not null && (await LoadAsync(crashing)).NextRunAtUtc > DateTimeOffset.UtcNow);
        await worker.StopAsync(CancellationToken.None);

        Assert.Null((await LoadAsync(crashing)).LockedUntilUtc);
        Assert.Contains(logs.Messages, m => m.Contains(crashing.MonitorId.ToString()));
        Assert.DoesNotContain(logs.Messages, m => m.Contains("secret-in-exception"));
    }

    [Fact]
    public async Task Worker_Stopping_ReleasesTheLeasesOfChecksInFlight()
    {
        var monitor = await CreateAsync("in flight");
        var started = new TaskCompletionSource();
        _runner.DuringCancellable = async ct =>
        {
            started.TrySetResult();
            await Task.Delay(Timeout.Infinite, ct);
        };

        using var worker = new CheckSchedulerWorker(
            _factory.Services.GetRequiredService<IServiceScopeFactory>(), TimeProvider.System, new ListLogger());
        await worker.StartAsync(CancellationToken.None);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(20));
        await worker.StopAsync(CancellationToken.None);

        var saved = await LoadAsync(monitor);
        Assert.Null(saved.LockedUntilUtc);
        Assert.True(saved.NextRunAtUtc <= DateTimeOffset.UtcNow);
    }

    private static async Task WaitUntilAsync(Func<Task<bool>> condition)
    {
        for (var i = 0; i < 100; i++)
        {
            if (await condition())
            {
                return;
            }

            await Task.Delay(200);
        }

        Assert.Fail("Timed out waiting for the worker.");
    }

    private string Url(MonitorRef monitor) => $"/api/teams/{_teamId}/monitors/{monitor.MonitorId}";

    private async Task<MonitorRef> CreateAsync(string name, string url = "https://example.com/", string? teamId = null)
    {
        teamId ??= _teamId;
        var monitor = await _client.CreateMonitorAsync(teamId, ApiTestExtensions.MonitorBody(name, url));
        return new MonitorRef(Guid.Parse(teamId), Guid.Parse(monitor.Id("monitorId")));
    }

    private Task SetAsync(MonitorRef monitor, DateTimeOffset next, DateTimeOffset? lockedUntil = null) =>
        WithDbAsync(db => db.Monitors.Where(m => m.Id == monitor.MonitorId).ExecuteUpdateAsync(s => s
            .SetProperty(m => m.NextRunAtUtc, next)
            .SetProperty(m => m.LockedUntilUtc, lockedUntil)));

    private Task<Monitor> LoadAsync(MonitorRef monitor) =>
        WithDbAsync(db => db.Monitors.AsNoTracking().SingleAsync(m => m.Id == monitor.MonitorId));

    private async Task<DateTimeOffset?> NextDueAtAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ICheckStore>().GetNextDueAtAsync(CancellationToken.None);
    }

    private async Task<IReadOnlyList<MonitorRef>> ClaimAsync(int max, DateTimeOffset now)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ICheckStore>()
            .ClaimDueAsync(max, now, now.AddMinutes(3), CancellationToken.None);
    }

    private async Task<CheckResult?> RunScheduledAsync(MonitorRef monitor)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<CheckExecutor>().RunScheduledAsync(monitor, CancellationToken.None);
    }

    private async Task<T> WithDbAsync<T>(Func<YuzuyDbContext, Task<T>> action)
    {
        using var scope = _factory.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<YuzuyDbContext>());
    }

    private sealed class ListLogger : ILogger<CheckSchedulerWorker>
    {
        private readonly List<string> _messages = [];

        public IReadOnlyList<string> Messages
        {
            get
            {
                lock (_messages)
                {
                    return [.. _messages];
                }
            }
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? ex, Func<TState, Exception?, string> format)
        {
            lock (_messages)
            {
                _messages.Add(format(state, ex) + ex);
            }
        }
    }
}
