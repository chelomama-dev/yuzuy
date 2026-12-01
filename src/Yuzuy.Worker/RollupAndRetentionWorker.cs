using Yuzuy.Application.Stats;

namespace Yuzuy.Worker;

/// <summary>
/// Periodically aggregates raw check results into <c>MonitorHourlyStats</c> buckets and prunes raw check results older
/// than 30 days.
/// </summary>
public sealed class RollupAndRetentionWorker(
    IServiceScopeFactory scopes,
    TimeProvider clock,
    ILogger<RollupAndRetentionWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Rollup and retention worker started.");

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await RunOnceAsync(stoppingToken);
                await Task.Delay(Interval, clock, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down.
        }

        logger.LogInformation("Rollup and retention worker stopped.");
    }

    internal async Task RunOnceAsync(CancellationToken ct)
    {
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
