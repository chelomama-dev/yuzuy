using Microsoft.EntityFrameworkCore;
using Yuzuy.Application.Common;
using Yuzuy.Domain.Incidents;

namespace Yuzuy.Infrastructure.Persistence;

public sealed class IncidentRepository(YuzuyDbContext db) : IIncidentRepository
{
    public async Task<IReadOnlyList<IncidentListItem>> ListAsync(
        Guid teamId,
        Guid? monitorId,
        IncidentStatus? status,
        int limit,
        CancellationToken ct)
    {
        var incidents = db.Incidents.AsNoTracking().Where(i => i.TeamId == teamId);
        if (monitorId is not null)
        {
            incidents = incidents.Where(i => i.MonitorId == monitorId);
        }

        if (status is not null)
        {
            incidents = incidents.Where(i => i.Status == status);
        }

        var query =
            from i in incidents
            join m in db.Monitors.AsNoTracking() on i.MonitorId equals m.Id
            join u in db.Users.AsNoTracking() on i.AcknowledgedByUserId equals u.Id into users
            from ackUser in users.DefaultIfEmpty()
            orderby i.StartedAtUtc descending, i.Id descending
            select new IncidentListItem(
                i.Id,
                i.MonitorId,
                m.Name,
                m.Kind,
                i.Status,
                i.Severity,
                i.ErrorSummary,
                i.StartedAtUtc,
                i.ResolvedAtUtc,
                i.AcknowledgedAtUtc,
                i.AcknowledgedByUserId,
                ackUser != null ? ackUser.DisplayName : null);

        return await query.Take(limit).ToListAsync(ct);
    }

    public Task<IncidentDetailItem?> GetDetailAsync(Guid teamId, Guid incidentId, CancellationToken ct)
    {
        var query =
            from i in db.Incidents.AsNoTracking()
            where i.TeamId == teamId && i.Id == incidentId
            join m in db.Monitors.AsNoTracking() on i.MonitorId equals m.Id
            join u in db.Users.AsNoTracking() on i.AcknowledgedByUserId equals u.Id into users
            from ackUser in users.DefaultIfEmpty()
            select new IncidentDetailItem(
                i.Id,
                i.MonitorId,
                m.Name,
                m.Kind,
                m.Url,
                i.Status,
                i.Severity,
                i.ErrorSummary,
                i.StartedAtUtc,
                i.ResolvedAtUtc,
                i.AcknowledgedAtUtc,
                i.AcknowledgedByUserId,
                ackUser != null ? ackUser.DisplayName : null,
                i.LastOkSnapshot,
                i.FailureSnapshot);

        return query.FirstOrDefaultAsync(ct);
    }

    public Task<Incident?> GetForUpdateAsync(Guid teamId, Guid incidentId, CancellationToken ct) =>
        db.Incidents.FirstOrDefaultAsync(i => i.TeamId == teamId && i.Id == incidentId, ct);

    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
