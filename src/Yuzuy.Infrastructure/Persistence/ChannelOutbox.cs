using Microsoft.EntityFrameworkCore;
using Yuzuy.Application.Alerts.Channels;

namespace Yuzuy.Infrastructure.Persistence;

public sealed class ChannelOutbox(YuzuyDbContext db) : IChannelOutbox
{
    public async Task<IReadOnlyList<ClaimedChannelAlert>> ClaimDueAsync(
        int max, DateTimeOffset nowUtc, DateTimeOffset leaseUntilUtc, CancellationToken ct)
    {
        // Same claim as the check scheduler: UPDLOCK keeps the rows ours, READPAST skips what other replicas hold.
        // An alert also waits for its channel's earlier ones, or "resolved" could overtake a "down" being retried. That
        // subquery can't see a claim another replica hasn't committed, so claims go one at a time.
        var ids = await db.Database
            .SqlQuery<Guid>($"""
                SET NOCOUNT, XACT_ABORT ON;
                BEGIN TRANSACTION;
                EXEC sp_getapplock @Resource = 'channel-outbox-claim', @LockMode = 'Exclusive';
                WITH due AS (
                    SELECT TOP ({max}) o.Id, o.LockedUntilUtc
                    FROM ChannelOutbox o WITH (UPDLOCK, READPAST, ROWLOCK)
                    WHERE o.NextAttemptAtUtc <= {nowUtc}
                        AND (o.LockedUntilUtc IS NULL OR o.LockedUntilUtc <= {nowUtc})
                        AND NOT EXISTS (
                            SELECT 1
                            FROM ChannelOutbox earlier
                            WHERE earlier.ChannelId = o.ChannelId
                                AND earlier.OccurredAtUtc < o.OccurredAtUtc
                                AND (earlier.NextAttemptAtUtc > {nowUtc} OR earlier.LockedUntilUtc > {nowUtc})
                        )
                    ORDER BY o.OccurredAtUtc
                )
                UPDATE due
                SET LockedUntilUtc = {leaseUntilUtc}
                OUTPUT inserted.Id AS Value;
                COMMIT;
                """)
            .ToListAsync(ct);

        if (ids.Count == 0)
        {
            return [];
        }

        var rows = await db.ChannelOutbox
            .AsNoTracking()
            .Where(m => ids.Contains(m.Id))
            .Join(db.AlertChannels.AsNoTracking(), m => m.ChannelId, c => c.Id, (m, c) => new { Message = m, Channel = c })
            .OrderBy(r => r.Message.OccurredAtUtc)
            .ToListAsync(ct);
        return rows.Select(r => new ClaimedChannelAlert(r.Message, r.Channel)).ToList();
    }

    public Task RemoveAsync(Guid id, DateTimeOffset leaseUntilUtc, CancellationToken ct) =>
        db.ChannelOutbox.Where(m => m.Id == id && m.LockedUntilUtc == leaseUntilUtc).ExecuteDeleteAsync(ct);

    public Task RetryLaterAsync(
        Guid id, int attempts, DateTimeOffset nextAttemptAtUtc, DateTimeOffset leaseUntilUtc, CancellationToken ct) =>
        db.ChannelOutbox
            .Where(m => m.Id == id && m.LockedUntilUtc == leaseUntilUtc)
            .ExecuteUpdateAsync(
                s => s
                    .SetProperty(m => m.Attempts, attempts)
                    .SetProperty(m => m.NextAttemptAtUtc, nextAttemptAtUtc)
                    .SetProperty(m => m.LockedUntilUtc, (DateTimeOffset?)null),
                ct);

    public Task<int> RemoveOccurredBeforeAsync(DateTimeOffset occurredBeforeUtc, CancellationToken ct) =>
        db.ChannelOutbox.Where(m => m.OccurredAtUtc < occurredBeforeUtc).ExecuteDeleteAsync(ct);
}
