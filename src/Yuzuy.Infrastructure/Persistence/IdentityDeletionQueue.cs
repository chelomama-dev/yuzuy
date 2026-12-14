using Microsoft.EntityFrameworkCore;
using Yuzuy.Application.Me.IdentityDeletions;
using Yuzuy.Domain.Users;

namespace Yuzuy.Infrastructure.Persistence;

public sealed class IdentityDeletionQueue(YuzuyDbContext db) : IIdentityDeletionQueue
{
    public void Enqueue(string entraOid, DateTimeOffset nowUtc) =>
        db.IdentityDeletions.Add(new IdentityDeletion
        {
            EntraOid = entraOid,
            RequestedAtUtc = nowUtc,
            NextAttemptAtUtc = nowUtc,
        });

    public async Task<IReadOnlyList<ClaimedIdentityDeletion>> ClaimDueAsync(
        int max,
        DateTimeOffset nowUtc,
        DateTimeOffset leaseUntilUtc,
        CancellationToken ct)
    {
        // Same claim as the email outbox: UPDLOCK keeps the rows ours, READPAST skips what other replicas hold.
        var ids = await db.Database
            .SqlQuery<Guid>($"""
                WITH due AS (
                    SELECT TOP ({max}) Id, LockedUntilUtc
                    FROM IdentityDeletions WITH (UPDLOCK, READPAST, ROWLOCK)
                    WHERE NextAttemptAtUtc <= {nowUtc}
                        AND (LockedUntilUtc IS NULL OR LockedUntilUtc <= {nowUtc})
                    ORDER BY NextAttemptAtUtc
                )
                UPDATE due
                SET LockedUntilUtc = {leaseUntilUtc}
                OUTPUT inserted.Id AS Value
                """)
            .ToListAsync(ct);

        if (ids.Count == 0)
        {
            return [];
        }

        return await db.IdentityDeletions
            .AsNoTracking()
            .Where(d => ids.Contains(d.Id))
            .OrderBy(d => d.NextAttemptAtUtc)
            .Select(d => new ClaimedIdentityDeletion(d.Id, d.EntraOid, d.Attempts))
            .ToListAsync(ct);
    }

    public Task RemoveAsync(Guid id, DateTimeOffset leaseUntilUtc, CancellationToken ct) =>
        db.IdentityDeletions
            .Where(d => d.Id == id && d.LockedUntilUtc == leaseUntilUtc)
            .ExecuteDeleteAsync(ct);

    public Task RetryLaterAsync(
        Guid id,
        int attempts,
        DateTimeOffset nextAttemptAtUtc,
        DateTimeOffset leaseUntilUtc,
        CancellationToken ct) =>
        db.IdentityDeletions
            .Where(d => d.Id == id && d.LockedUntilUtc == leaseUntilUtc)
            .ExecuteUpdateAsync(
                s => s
                    .SetProperty(d => d.Attempts, attempts)
                    .SetProperty(d => d.NextAttemptAtUtc, nextAttemptAtUtc)
                    .SetProperty(d => d.LockedUntilUtc, (DateTimeOffset?)null),
                ct);
}
