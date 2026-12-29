using Microsoft.EntityFrameworkCore;
using Yuzuy.Application.Common;
using Yuzuy.Domain.Incidents;
using Yuzuy.Domain.Monitors;

namespace Yuzuy.Infrastructure.Persistence;

public sealed class HeartbeatRepository(YuzuyDbContext db) : IHeartbeatRepository
{
    private IQueryable<Monitor> Heartbeats(Guid teamId) =>
        db.Monitors.Where(m => m.TeamId == teamId && m.Kind == MonitorKind.Heartbeat);

    public async Task<IReadOnlyList<Monitor>> ListAsync(Guid teamId, Guid? projectId, CancellationToken ct) =>
        await Heartbeats(teamId)
            .AsNoTracking()
            .Where(m => projectId == null || m.ProjectId == projectId)
            .OrderBy(m => m.Name)
            .ThenBy(m => m.Id)
            .ToListAsync(ct);

    public Task<Monitor?> GetAsync(Guid teamId, Guid monitorId, CancellationToken ct) =>
        Heartbeats(teamId).FirstOrDefaultAsync(m => m.Id == monitorId, ct);

    public Task<bool> ExistsAsync(Guid teamId, Guid monitorId, CancellationToken ct) =>
        Heartbeats(teamId).AnyAsync(m => m.Id == monitorId, ct);

    public async Task<bool> DeleteAsync(Guid teamId, Guid monitorId, CancellationToken ct) =>
        await Heartbeats(teamId).Where(m => m.Id == monitorId).ExecuteDeleteAsync(ct) > 0;

    // The only query without a TeamId: the token itself is the credential.
    public Task<PingTarget?> FindByTokenHashAsync(byte[] tokenHash, CancellationToken ct) =>
        db.Monitors
            .Where(m => m.PingTokenHash == tokenHash)
            .Select(m => new PingTarget(m.TeamId, m.Id, m.Status, m.IsPaused, m.IntervalSeconds, m.GraceSeconds))
            .FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<DateTimeOffset>> ListResultTimesAsync(
        Guid teamId,
        Guid monitorId,
        DateTimeOffset sinceUtc,
        CancellationToken ct) =>
        await db.CheckResults
            .Where(c => c.TeamId == teamId && c.MonitorId == monitorId && c.ExecutedAtUtc > sinceUtc)
            .Select(c => c.ExecutedAtUtc)
            .ToListAsync(ct);

    public Task<Incident?> GetOpenIncidentAsync(Guid teamId, Guid monitorId, CancellationToken ct) =>
        db.Incidents.FirstOrDefaultAsync(
            i => i.TeamId == teamId && i.MonitorId == monitorId && i.Status == IncidentStatus.Open, ct);

    public async Task<bool> TryExtendAsync(
        Guid teamId,
        Guid monitorId,
        MonitorStatus status,
        DateTimeOffset pingAtUtc,
        DateTimeOffset nextDeadlineUtc,
        CancellationToken ct) =>
        await Heartbeats(teamId)
            .Where(m => m.Id == monitorId && (m.IsPaused || m.Status == status))
            .ExecuteUpdateAsync(
                s => s
                    .SetProperty(m => m.LastPingAtUtc, pingAtUtc)
                    .SetProperty(m => m.LastSignalStatus, status)
                    .SetProperty(m => m.NextRunAtUtc, nextDeadlineUtc)
                    .SetProperty(m => m.LockedUntilUtc, (DateTimeOffset?)null),
                ct) > 0;
}
