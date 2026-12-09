using Yuzuy.Application.Alerts.Email;

namespace Yuzuy.Worker;

/// <summary>Drains the alert email outbox (ADR 0009). The pacing lives in <see cref="EmailOutboxProcessor"/>.</summary>
public sealed class EmailDispatchWorker(
    IServiceScopeFactory scopes,
    TimeProvider clock,
    ILogger<EmailDispatchWorker> logger) : BackgroundService
{
    public static readonly TimeSpan IdlePoll = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            TimeSpan wait;
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var processor = scope.ServiceProvider.GetRequiredService<EmailOutboxProcessor>();
                var batch = await processor.ProcessBatchAsync(stoppingToken);

                wait = batch.RateLimitedFor is { } pause
                    ? (pause > TimeSpan.Zero ? pause : TimeSpan.FromSeconds(1))
                    : batch.Claimed == 0 ? IdlePoll : TimeSpan.Zero;
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Alert email dispatch loop failed; retrying shortly.");
                wait = IdlePoll;
            }

            if (wait > TimeSpan.Zero)
            {
                await Task.Delay(wait, clock, stoppingToken);
            }
        }
    }
}
