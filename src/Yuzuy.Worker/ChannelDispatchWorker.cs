using Yuzuy.Application.Alerts.Channels;

namespace Yuzuy.Worker;

/// <summary>Drains the alert channel outbox. Limits and retries live in <see cref="ChannelOutboxProcessor"/>.</summary>
public sealed class ChannelDispatchWorker(
    IServiceScopeFactory scopes,
    TimeProvider clock,
    ILogger<ChannelDispatchWorker> logger) : BackgroundService
{
    /// <summary>Also the most an alert waits before going out.</summary>
    private static readonly TimeSpan IdlePoll = TimeSpan.FromSeconds(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var claimed = 0;
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                claimed = await scope.ServiceProvider.GetRequiredService<ChannelOutboxProcessor>().ProcessBatchAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Alert channel dispatch failed; retrying shortly.");
            }

            if (claimed < ChannelOutboxProcessor.BatchSize)
            {
                await Task.Delay(IdlePoll, clock, stoppingToken);
            }
        }
    }
}
