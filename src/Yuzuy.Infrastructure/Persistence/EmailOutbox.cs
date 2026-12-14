using Microsoft.EntityFrameworkCore;
using Yuzuy.Application.Alerts.Email;

namespace Yuzuy.Infrastructure.Persistence;

public sealed class EmailOutbox(YuzuyDbContext db) : IEmailOutbox
{
    public async Task<IReadOnlyList<ClaimedEmail>> ClaimDueAsync(
        int max,
        DateTimeOffset nowUtc,
        DateTimeOffset leaseUntilUtc,
        CancellationToken ct)
    {
        // Same claim as the check scheduler: UPDLOCK keeps the rows ours, READPAST skips what other replicas hold.
        var ids = await db.Database
            .SqlQuery<Guid>($"""
                WITH due AS (
                    SELECT TOP ({max}) Id, LockedUntilUtc
                    FROM EmailOutbox WITH (UPDLOCK, READPAST, ROWLOCK)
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

        var rows = await (
                from e in db.EmailOutbox.AsNoTracking()
                where ids.Contains(e.Id)
                join u in db.Users.AsNoTracking() on e.UserId equals u.Id
                orderby e.NextAttemptAtUtc
                select new ClaimedEmail(
                    e.Id,
                    e.UserId,
                    e.TeamId,
                    e.MonitorId,
                    e.IncidentId,
                    e.AlertType,
                    e.MonitorName,
                    e.Severity,
                    e.ErrorSummary,
                    e.SslDaysRemaining,
                    e.OccurredAtUtc,
                    e.Attempts,
                    u.Email,
                    u.TimeZone,
                    u.Language,
                    u.EmailAlertsEnabled,
                    db.TeamMembers.Any(m => m.TeamId == e.TeamId && m.UserId == e.UserId)))
            .ToListAsync(ct);

        return rows;
    }

    public Task RemoveAsync(Guid id, DateTimeOffset leaseUntilUtc, CancellationToken ct) =>
        db.EmailOutbox
            .Where(e => e.Id == id && e.LockedUntilUtc == leaseUntilUtc)
            .ExecuteDeleteAsync(ct);

    public Task RetryLaterAsync(
        Guid id,
        int attempts,
        DateTimeOffset nextAttemptAtUtc,
        DateTimeOffset leaseUntilUtc,
        CancellationToken ct) =>
        db.EmailOutbox
            .Where(e => e.Id == id && e.LockedUntilUtc == leaseUntilUtc)
            .ExecuteUpdateAsync(
                s => s
                    .SetProperty(e => e.Attempts, attempts)
                    .SetProperty(e => e.NextAttemptAtUtc, nextAttemptAtUtc)
                    .SetProperty(e => e.LockedUntilUtc, (DateTimeOffset?)null),
                ct);

    public Task<int> RemoveCreatedBeforeAsync(DateTimeOffset createdBeforeUtc, CancellationToken ct) =>
        db.EmailOutbox.Where(e => e.CreatedAtUtc < createdBeforeUtc).ExecuteDeleteAsync(ct);
}
