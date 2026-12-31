using Microsoft.Extensions.Logging;

namespace Yuzuy.Application.Alerts.Channels;

/// <summary>
/// Sends one batch of alerts to channels. Each channel gets its alerts one by one and in order, while several channels
/// go side by side, and a slow one gives up its place after
/// <see cref="ChannelBudget"/> so that it doesn't hold back other teams.
/// </summary>
public sealed class ChannelOutboxProcessor(
    IChannelOutbox outbox,
    IAlertChannelRepository channels,
    IChannelSender sender,
    ChannelComposer composer,
    TimeProvider clock,
    ILogger<ChannelOutboxProcessor> logger)
{
    public const int BatchSize = 40;

    /// <summary>
    /// Per batch, under Discord's 5 every 2 seconds. With the sender's 8-second timeout, it also keeps the longest
    /// batch well inside <see cref="Lease"/>.
    /// </summary>
    public const int MaxPerChannel = 4;

    public const int MaxAttempts = 5;

    private const int MaxConcurrentChannels = 20;

    /// <summary>Once a channel has used this much of a batch, its other alerts wait for the next one.</summary>
    public static readonly TimeSpan ChannelBudget = TimeSpan.FromSeconds(5);

    public static readonly TimeSpan MaxAge = TimeSpan.FromHours(24);
    public static readonly TimeSpan Lease = TimeSpan.FromMinutes(5);

    /// <summary>When a channel has more than <see cref="MaxPerChannel"/>, the wait before its next ones.</summary>
    public static readonly TimeSpan Spacing = TimeSpan.FromSeconds(5);

    /// <summary>Returns how many alerts it claimed.</summary>
    public async Task<int> ProcessBatchAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var expired = await outbox.RemoveOccurredBeforeAsync(now - MaxAge, ct);
        if (expired > 0)
        {
            logger.LogWarning("Dropped {Count} channel alert(s) older than {Hours} h without sending them.", expired, MaxAge.TotalHours);
        }

        var lease = now + Lease;
        var claimed = await outbox.ClaimDueAsync(BatchSize, now, lease, ct);

        // Everything below shares one DbContext, which can't run two commands at once.
        using var database = new SemaphoreSlim(1);
        await Parallel.ForEachAsync(
            claimed.GroupBy(c => c.Message.ChannelId),
            new ParallelOptions { MaxDegreeOfParallelism = MaxConcurrentChannels, CancellationToken = ct },
            async (group, _) =>
            {
                try
                {
                    await SendToChannelAsync([.. group], lease, database, ct);
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    // Only this channel's: throwing would cancel the requests of all the others. The lease brings them back.
                    logger.LogError(ex, "Sending alerts to channel {ChannelId} failed.", group.Key);
                }
            });

        return claimed.Count;
    }

    private async Task SendToChannelAsync(
        IReadOnlyList<ClaimedChannelAlert> alerts,
        DateTimeOffset lease,
        SemaphoreSlim database,
        CancellationToken ct)
    {
        // CancellationToken.None: once an alert is out, a shutdown must not leave its row behind to be sent again.
        async Task SaveAsync(Func<Task> save)
        {
            await database.WaitAsync(CancellationToken.None);
            try
            {
                await save();
            }
            finally
            {
                database.Release();
            }
        }

        Task HandBackAsync(int from, DateTimeOffset retryAt) => SaveAsync(async () =>
        {
            foreach (var (message, _) in alerts.Skip(from))
            {
                await outbox.RetryLaterAsync(message.Id, message.Attempts, retryAt, lease, CancellationToken.None);
            }
        });

        var started = clock.GetTimestamp();
        for (var i = 0; i < alerts.Count; i++)
        {
            if (i == MaxPerChannel || clock.GetElapsedTime(started) > ChannelBudget)
            {
                await HandBackAsync(i, clock.GetUtcNow() + Spacing);
                return;
            }

            var (message, channel) = alerts[i];
            var result = composer.Compose(channel, message) is { } request
                ? await sender.SendAsync(request, ct)
                : new ChannelSendResult(ChannelSendStatus.Failed, ChannelErrors.Unreadable);

            switch (result.Status)
            {
                case ChannelSendStatus.Sent:
                    await SaveAsync(async () =>
                    {
                        await outbox.RemoveAsync(message.Id, lease, CancellationToken.None);
                        await channels.SetSentAsync(channel.Id, clock.GetUtcNow(), CancellationToken.None);
                    });
                    break;

                case ChannelSendStatus.Gone:
                    await SaveAsync(() => channels.DisableAsync(
                        channel.Id, result.Error ?? ChannelErrors.Connection, clock.GetUtcNow(), CancellationToken.None));
                    logger.LogInformation("Turned off alert channel {ChannelId}: {Error}.", channel.Id, result.Error);
                    return;

                case ChannelSendStatus.RateLimited:
                    await SaveAsync(() => channels.SetErrorAsync(channel.Id, result.Error ?? "HTTP 429", CancellationToken.None));
                    await HandBackAsync(i, clock.GetUtcNow() + (result.RetryAfter ?? TimeSpan.FromMinutes(1)));
                    return;

                default:
                    var attempts = message.Attempts + 1;
                    var retryAt = clock.GetUtcNow() + Backoff(attempts);
                    await SaveAsync(async () =>
                    {
                        await channels.SetErrorAsync(channel.Id, result.Error ?? ChannelErrors.Connection, CancellationToken.None);
                        if (attempts >= MaxAttempts)
                        {
                            await outbox.RemoveAsync(message.Id, lease, CancellationToken.None);
                        }
                        else
                        {
                            await outbox.RetryLaterAsync(message.Id, attempts, retryAt, lease, CancellationToken.None);
                        }
                    });
                    // The next ones would fail too, and "resolved" must not arrive before "down".
                    await HandBackAsync(i + 1, retryAt);
                    return;
            }
        }
    }

    /// <summary>1, 2, 4, 8 minutes.</summary>
    public static TimeSpan Backoff(int attempts) => TimeSpan.FromMinutes(Math.Pow(2, attempts - 1));
}
