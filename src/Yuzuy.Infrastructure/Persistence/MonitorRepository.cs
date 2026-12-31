using Microsoft.EntityFrameworkCore;
using Yuzuy.Application.Common;
using Yuzuy.Application.Monitors;
using Yuzuy.Domain.Monitors;

namespace Yuzuy.Infrastructure.Persistence;

public sealed class MonitorRepository(YuzuyDbContext db) : IMonitorRepository
{
    private IQueryable<Monitor> HttpMonitors(Guid teamId) =>
        db.Monitors.Where(m => m.TeamId == teamId && m.Kind == MonitorKind.Http);

    public async Task<IReadOnlyList<MonitorListItem>> ListAsync(
        Guid teamId,
        Guid? projectId,
        MonitorStatus? status,
        CancellationToken ct)
    {
        var query = HttpMonitors(teamId).AsNoTracking();
        if (projectId is not null)
        {
            query = query.Where(m => m.ProjectId == projectId);
        }

        if (status is not null)
        {
            query = query.Where(m => m.Status == status);
        }

        return await query
            .OrderBy(m => m.Name)
            .ThenBy(m => m.Id)
            .Select(m => new MonitorListItem(
                m.Id,
                m.ProjectId,
                m.Name,
                m.Url,
                m.HttpMethod,
                m.IntervalSeconds,
                m.TimeoutMs,
                m.Status,
                m.IsPaused,
                m.LastCheckedAtUtc,
                m.LastTotalMs,
                m.SslExpiresAtUtc,
                m.BlockedInSpainBy,
                m.BlockedInSpainSeenAtUtc,
                m.CreatedAtUtc))
            .ToListAsync(ct);
    }

    public Task<Monitor?> GetAsync(Guid teamId, Guid monitorId, CancellationToken ct) =>
        HttpMonitors(teamId)
            .Include(m => m.Assertions)
            .FirstOrDefaultAsync(m => m.Id == monitorId, ct);

    public Task<bool> ExistsAsync(Guid teamId, Guid monitorId, CancellationToken ct) =>
        HttpMonitors(teamId).AnyAsync(m => m.Id == monitorId, ct);

    public Task<int> CountAsync(Guid teamId, CancellationToken ct) =>
        db.Monitors.CountAsync(m => m.TeamId == teamId, ct);

    public void Add(Monitor monitor) => db.Monitors.Add(monitor);

    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    public async Task<bool> DeleteAsync(Guid teamId, Guid monitorId, CancellationToken ct) =>
        await HttpMonitors(teamId)
            .Where(m => m.Id == monitorId)
            .ExecuteDeleteAsync(ct) > 0;

    public async Task<IReadOnlyDictionary<Guid, double>> GetUptimeAsync(
        Guid teamId,
        IReadOnlyCollection<Guid> monitorIds,
        DateTimeOffset sinceUtc,
        CancellationToken ct)
    {
        var rows = await db.CheckResults
            .AsNoTracking()
            .Where(c => c.TeamId == teamId && monitorIds.Contains(c.MonitorId) && c.ExecutedAtUtc >= sinceUtc)
            .GroupBy(c => c.MonitorId)
            .Select(g => new
            {
                MonitorId = g.Key,
                Total = g.Count(),
                Available = g.Count(c => c.Status != MonitorStatus.Down)
            })
            .ToListAsync(ct);

        return rows.ToDictionary(r => r.MonitorId, r => Math.Round(100.0 * r.Available / r.Total, 2));
    }

    public async Task<IReadOnlyList<CheckResult>> ListChecksAsync(
        Guid teamId,
        Guid monitorId,
        int limit,
        CancellationToken ct) =>
        await db.CheckResults
            .AsNoTracking()
            .Where(c => c.TeamId == teamId && c.MonitorId == monitorId)
            .OrderByDescending(c => c.ExecutedAtUtc)
            .ThenByDescending(c => c.Id)
            .Take(limit)
            .ToListAsync(ct);
}
