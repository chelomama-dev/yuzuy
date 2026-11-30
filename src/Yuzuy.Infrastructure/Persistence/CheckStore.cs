using Microsoft.EntityFrameworkCore;
using Yuzuy.Application.Checks;
using Yuzuy.Application.Common;
using Yuzuy.Domain.Monitors;

namespace Yuzuy.Infrastructure.Persistence;

public sealed class CheckStore(YuzuyDbContext db) : ICheckStore
{
    public async Task<IReadOnlyList<MonitorRef>> ClaimDueAsync(
        int max,
        DateTimeOffset nowUtc,
        DateTimeOffset leaseUntilUtc,
        CancellationToken ct) =>
        // UPDLOCK: no one else can take the rows we picked. READPAST: skip the rows other replicas are picking right
        // now instead of queueing behind them. ROWLOCK: don't let that skip whole pages.
        await db.Database
            .SqlQuery<MonitorRef>($"""
                WITH due AS (
                    SELECT TOP ({max}) Id, TeamId, LockedUntilUtc
                    FROM Monitors WITH (UPDLOCK, READPAST, ROWLOCK)
                    WHERE IsPaused = 0
                        AND NextRunAtUtc <= {nowUtc}
                        AND (LockedUntilUtc IS NULL OR LockedUntilUtc <= {nowUtc})
                    ORDER BY NextRunAtUtc
                )
                UPDATE due
                SET LockedUntilUtc = {leaseUntilUtc}
                OUTPUT inserted.TeamId, inserted.Id AS MonitorId
                """)
            .ToListAsync(ct);

    public Task<Monitor?> GetForCheckAsync(MonitorRef monitor, CancellationToken ct) =>
        db.Monitors
            .AsNoTracking()
            .Include(m => m.Assertions)
            .FirstOrDefaultAsync(m => m.TeamId == monitor.TeamId && m.Id == monitor.MonitorId, ct);

    public async Task<bool> TryRecordAsync(
        CheckResult result,
        CheckOutcome outcome,
        DateTimeOffset? nextRunAtUtc,
        CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var updated = await db.Monitors
            .Where(m => m.TeamId == result.TeamId && m.Id == result.MonitorId)
            .ExecuteUpdateAsync(
                s =>
                {
                    s.SetProperty(m => m.Status, m => m.IsPaused ? MonitorStatus.Paused : result.Status);
                    s.SetProperty(m => m.LastCheckedAtUtc, result.ExecutedAtUtc);
                    s.SetProperty(m => m.LastTotalMs, result.TotalMs);

                    // Keep the last known certificate when this attempt never got to see one.
                    if (outcome.SslExpiresAtUtc is not null)
                    {
                        s.SetProperty(m => m.SslExpiresAtUtc, outcome.SslExpiresAtUtc);
                        s.SetProperty(m => m.SslIssuer, outcome.SslIssuer);
                    }

                    if (nextRunAtUtc is not null)
                    {
                        s.SetProperty(m => m.NextRunAtUtc, nextRunAtUtc.Value);
                        s.SetProperty(m => m.LockedUntilUtc, (DateTimeOffset?)null);
                    }
                },
                ct);

        if (updated == 0)
        {
            return false;
        }

        db.CheckResults.Add(result);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    public Task RescheduleAsync(MonitorRef monitor, DateTimeOffset nextRunAtUtc, CancellationToken ct) =>
        db.Monitors
            .Where(m => m.TeamId == monitor.TeamId && m.Id == monitor.MonitorId)
            .ExecuteUpdateAsync(
                s => s
                    .SetProperty(m => m.NextRunAtUtc, nextRunAtUtc)
                    .SetProperty(m => m.LockedUntilUtc, (DateTimeOffset?)null),
                ct);
}
