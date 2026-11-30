using Yuzuy.Application.Checks;
using Yuzuy.Application.Common;

namespace Yuzuy.Worker;

/// <summary>
/// Claims due monitors and runs their checks side by side, so a slow target only holds its own slot. Safe to run in
/// several replicas: a monitor is leased to one of them at a time.
/// </summary>
public sealed class CheckSchedulerWorker(
    IServiceScopeFactory scopes,
    TimeProvider clock,
    ILogger<CheckSchedulerWorker> logger) : BackgroundService
{
    private const int MaxConcurrentChecks = 32;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);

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
                if (freeSlots > 0)
                {
                    foreach (var monitor in await ClaimAsync(freeSlots, stoppingToken))
                    {
                        running.Add(RunAsync(monitor, stoppingToken));
                    }
                }

                await Task.Delay(PollInterval, clock, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down.
        }

        await Task.WhenAll(running);
        logger.LogInformation("Check scheduler stopped.");
    }

    private async Task<IReadOnlyList<MonitorRef>> ClaimAsync(int max, CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var store = scope.ServiceProvider.GetRequiredService<ICheckStore>();
            var now = clock.GetUtcNow();
            return await store.ClaimDueAsync(max, now, now + Lease, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // The database may be briefly away (Azure SQL serverless resuming); the next poll tries again.
            logger.LogError(ex, "Could not claim due monitors.");
            return [];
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
