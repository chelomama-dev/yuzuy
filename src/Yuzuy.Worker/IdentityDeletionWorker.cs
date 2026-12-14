using Yuzuy.Application.Me.IdentityDeletions;

namespace Yuzuy.Worker;

/// <summary>
/// Deletes the Entra users of deleted accounts (ADR 0011). The retries live in <see cref="IdentityDeletionProcessor"/>.
/// Without <c>Graph</c> configuration it does nothing and the rows wait.
/// </summary>
public sealed class IdentityDeletionWorker(
    IServiceScopeFactory scopes,
    IServiceProvider services,
    TimeProvider clock,
    ILogger<IdentityDeletionWorker> logger) : BackgroundService
{
    public static readonly TimeSpan IdlePoll = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (services.GetService<IIdentityDirectory>() is null)
        {
            logger.LogWarning("Graph is not configured: deleted accounts keep their Entra users until it is.");
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            var wait = IdlePoll;
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var processor = scope.ServiceProvider.GetRequiredService<IdentityDeletionProcessor>();
                var claimed = await processor.ProcessBatchAsync(stoppingToken);
                if (claimed == IdentityDeletionProcessor.BatchSize)
                {
                    wait = TimeSpan.Zero;
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Identity deletion loop failed; retrying shortly.");
            }

            if (wait > TimeSpan.Zero)
            {
                await Task.Delay(wait, clock, stoppingToken);
            }
        }
    }
}
