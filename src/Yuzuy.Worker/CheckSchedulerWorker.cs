using Microsoft.Extensions.Options;
using Yuzuy.Application.Checks;
using Yuzuy.Application.Common;

namespace Yuzuy.Worker;

/// <summary>
/// Claims due monitors and runs their checks side by side, so a slow target only holds its own slot. Safe to run in
/// several replicas: a monitor is leased to one of them at a time. Between claims it sleeps as
/// <see cref="CheckSchedulePolicy"/> says, so an idle scheduler lets Azure SQL serverless auto-pause.
/// </summary>
public sealed class CheckSchedulerWorker(
    IServiceScopeFactory scopes,
    TimeProvider clock,
    ILogger<CheckSchedulerWorker> logger,
    IOptions<CheckSchedulePolicy>? policy = null,
    CheckActivity? activity = null) : BackgroundService
{
    private const int MaxConcurrentChecks = 32;
    private readonly CheckSchedulePolicy _policy = policy?.Value ?? new CheckSchedulePolicy();

    /// <summary>Outlives the longest run: two attempts of 30 s, the confirmation delay, and database time.</summary>
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(3);

    /// <summary>Delay before retrying a monitor whose check crashed, whatever its interval.</summary>
    private static readonly TimeSpan CrashRetryDelay = TimeSpan.FromMinutes(1);

    private static readonly TimeSpan ReleaseTimeout = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Check scheduler started.");
        var running = new List<Task>();

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                running.RemoveAll(t => t.IsCompleted);

                var freeSlots = MaxConcurrentChecks - running.Count;
                var delay = _policy.MinPollInterval;
                if (freeSlots > 0)
                {
                    var (claimed, nextDelay) = await ClaimAsync(freeSlots, stoppingToken);
                    running.AddRange(claimed.Select(monitor => RunAsync(monitor, stoppingToken)));
                    delay = nextDelay;
                }

                await Task.Delay(delay, clock, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down.
        }

        await Task.WhenAll(running);
        logger.LogInformation("Check scheduler stopped.");
    }

    /// <summary>Claims due monitors, then works out how long to sleep from when the next one is due.</summary>
    private async Task<(IReadOnlyList<MonitorRef> Claimed, TimeSpan Delay)> ClaimAsync(int max, CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var store = scope.ServiceProvider.GetRequiredService<ICheckStore>();
            var now = clock.GetUtcNow();
            var claimed = await store.ClaimDueAsync(max, now, now + Lease, ct);
            if (claimed.Count > 0)
            {
                activity?.MarkClaimed(now);
            }

            // A full batch means more may be due right now.
            var nextDueAt = claimed.Count == max ? now : await store.GetNextDueAtAsync(ct);
            return (claimed, _policy.NextDelay(clock.GetUtcNow(), nextDueAt));
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // The database may be briefly away (Azure SQL serverless resuming); try again within the max interval.
            logger.LogError(ex, "Could not claim due monitors.");
            return ([], _policy.MaxPollInterval);
        }
    }

    /// <summary>Never throws, so one check can't take the scheduler down.</summary>
    private async Task RunAsync(MonitorRef monitor, CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var executor = scope.ServiceProvider.GetRequiredService<CheckExecutor>();
            var result = await executor.RunScheduledAsync(monitor, ct);
            logger.LogDebug("Checked monitor {MonitorId}: {Status}.", monitor.MonitorId, result?.Status);
        }
        catch (Exception) when (ct.IsCancellationRequested)
        {
            await ReleaseAsync(monitor, clock.GetUtcNow());
        }
        catch (Exception ex)
        {
            // Only the type: the message could quote decrypted headers or body.
            logger.LogError("The check of monitor {MonitorId} crashed with {ExceptionType}.", monitor.MonitorId, ex.GetType().Name);
            await ReleaseAsync(monitor, clock.GetUtcNow() + CrashRetryDelay);
        }
    }

    private async Task ReleaseAsync(MonitorRef monitor, DateTimeOffset nextRunAtUtc)
    {
        try
        {
            using var timeout = new CancellationTokenSource(ReleaseTimeout);
            await using var scope = scopes.CreateAsyncScope();
            var store = scope.ServiceProvider.GetRequiredService<ICheckStore>();
            await store.RescheduleAsync(monitor, nextRunAtUtc, timeout.Token);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not release monitor {MonitorId}; its lease will expire.", monitor.MonitorId);
        }
    }
}
