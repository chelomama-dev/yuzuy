namespace Yuzuy.Worker;

public sealed class CheckSchedulerWorker(ILogger<CheckSchedulerWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Yuzuy check scheduler started.");

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            logger.LogDebug("Yuzuy check scheduler tick.");
        }
    }
}
