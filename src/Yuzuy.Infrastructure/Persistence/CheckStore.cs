using Microsoft.EntityFrameworkCore;
using Yuzuy.Application.Checks;
using Yuzuy.Application.Common;
using Yuzuy.Domain.Monitors;

namespace Yuzuy.Infrastructure.Persistence;

public sealed class CheckStore(YuzuyDbContext db) : ICheckStore
{
    public Task<IReadOnlyList<MonitorRef>> ClaimDueAsync(
        int max,
        DateTimeOffset nowUtc,
        DateTimeOffset leaseUntilUtc,
        CancellationToken ct) => throw new NotImplementedException();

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
