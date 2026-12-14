using Microsoft.Extensions.Logging;

namespace Yuzuy.Application.Me.IdentityDeletions;

/// <summary>
/// Deletes queued users from the identity provider, retrying with backoff until it works (ADR 0011). A failure never
/// drops a row: deleting the user's data is a promise, not a best effort.
/// </summary>
public sealed class IdentityDeletionProcessor(
    IIdentityDeletionQueue queue,
    IIdentityDirectory directory,
    TimeProvider clock,
    ILogger<IdentityDeletionProcessor> logger)
{
    public const int BatchSize = 10;

    /// <summary>After this many failures each new one is logged as an error, so it shows up in alerts.</summary>
    public const int AttemptsBeforeError = 5;

    public static readonly TimeSpan Lease = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan FirstRetry = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan MaxRetry = TimeSpan.FromHours(6);

    /// <summary>Handles one batch; returns how many rows it took.</summary>
    public async Task<int> ProcessBatchAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var leaseUntil = now + Lease;
        var batch = await queue.ClaimDueAsync(BatchSize, now, leaseUntil, ct);

        foreach (var item in batch)
        {
            if (!Guid.TryParse(item.EntraOid, out var oid))
            {
                // Graph ids are GUIDs: this one can never be deleted, and retrying would only hide the problem.
                logger.LogError("Dropping identity deletion {DeletionId}: '{EntraOid}' is not a Graph user id.", item.Id, item.EntraOid);
                await queue.RemoveAsync(item.Id, leaseUntil, ct);
                continue;
            }

            try
            {
                await directory.DeleteUserAsync(oid, ct);
                await queue.RemoveAsync(item.Id, leaseUntil, ct);
                logger.LogInformation("Deleted the identity of deletion {DeletionId}.", item.Id);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                var attempts = item.Attempts + 1;
                var retryIn = RetryDelay(attempts);
                await queue.RetryLaterAsync(item.Id, attempts, clock.GetUtcNow() + retryIn, leaseUntil, ct);

                var level = attempts >= AttemptsBeforeError ? LogLevel.Error : LogLevel.Warning;
                logger.Log(
                    level,
                    ex,
                    "Identity deletion {DeletionId} failed (attempt {Attempts}); retrying in {RetryIn}.",
                    item.Id,
                    attempts,
                    retryIn);
            }
        }

        return batch.Count;
    }

    /// <summary>1 min, 2, 4, ... up to 6 h.</summary>
    public static TimeSpan RetryDelay(int attempts)
    {
        var exponent = Math.Min(attempts - 1, 16);
        var delay = TimeSpan.FromTicks(FirstRetry.Ticks * (1L << Math.Max(exponent, 0)));
        return delay > MaxRetry ? MaxRetry : delay;
    }
}
