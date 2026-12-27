using Yuzuy.Application.Stats;

namespace Yuzuy.Worker;

/// <summary>
/// Periodically aggregates raw check results into <c>MonitorHourlyStats</c> buckets and applies the
/// retention of ADR 0015 (checks, buckets and incident snapshots). While nothing is being checked it runs only once a day, so it doesn't keep the database awake.
/// </summary>
public sealed class RollupAndRetentionWorker(
    IServiceScopeFactory scopes,
    TimeProvider clock,
    ILogger<RollupAndRetentionWorker> logger,
    CheckActivity? activity = null) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    /// <summary>Longest gap between runs, so retention still prunes when no checks run.</summary>
    private static readonly TimeSpan IdleInterval = TimeSpan.FromDays(1);

    private DateTimeOffset? _lastRunAtUtc;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Rollup and retention worker started.");

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                if (ShouldRun(clock.GetUtcNow()))
                {
                    await RunOnceAsync(stoppingToken);
                }

                await Task.Delay(Interval, clock, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down.
        }

        logger.LogInformation("Rollup and retention worker stopped.");
    }

    /// <summary>Runs on start, after checks were claimed since the last run, and at least once a day.</summary>
    internal bool ShouldRun(DateTimeOffset nowUtc) =>
        _lastRunAtUtc is not { } lastRun
        || activity?.LastClaimAtUtc >= lastRun
        || nowUtc - lastRun >= IdleInterval;

    internal async Task RunOnceAsync(CancellationToken ct)
    {
        _lastRunAtUtc = clock.GetUtcNow();

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var rollup = scope.ServiceProvider.GetRequiredService<MonitorStatsRollupService>();
            await rollup.RollupAndPruneAsync(ct: ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Hourly stats rollup and retention run failed.");
        }
    }
}
