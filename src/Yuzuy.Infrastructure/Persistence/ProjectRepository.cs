using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Yuzuy.Application.Common;
using Yuzuy.Application.Projects;
using Yuzuy.Domain.Monitors;
using Yuzuy.Domain.Projects;

namespace Yuzuy.Infrastructure.Persistence;

public sealed class ProjectRepository(YuzuyDbContext db) : IProjectRepository
{
    public async Task<IReadOnlyList<ProjectResponse>> ListAsync(Guid teamId, CancellationToken ct) =>
        await db.Projects
            .AsNoTracking()
            .Where(p => p.TeamId == teamId)
            .OrderBy(p => p.Name)
            .Select(p => new ProjectResponse(
                p.Id,
                p.Name,
                db.Monitors.Count(m => m.TeamId == teamId && m.ProjectId == p.Id && m.Kind == MonitorKind.Http),
                db.Monitors.Count(m => m.TeamId == teamId && m.ProjectId == p.Id && m.Kind == MonitorKind.Heartbeat),
                p.CreatedAtUtc))
            .ToListAsync(ct);

    public Task<Project?> GetAsync(Guid teamId, Guid projectId, CancellationToken ct) =>
        db.Projects.FirstOrDefaultAsync(p => p.TeamId == teamId && p.Id == projectId, ct);

    public Task<bool> ExistsAsync(Guid teamId, Guid projectId, CancellationToken ct) =>
        db.Projects.AnyAsync(p => p.TeamId == teamId && p.Id == projectId, ct);

    public Task<int> CountAsync(Guid teamId, CancellationToken ct) =>
        db.Projects.CountAsync(p => p.TeamId == teamId, ct);

    public Task<int> CountMonitorsAsync(Guid teamId, Guid projectId, MonitorKind kind, CancellationToken ct) =>
        db.Monitors.CountAsync(m => m.TeamId == teamId && m.ProjectId == projectId && m.Kind == kind, ct);

    public void Add(Project project) => db.Projects.Add(project);

    public async Task<bool> TrySaveChangesAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // The unique index is the only arbiter, so concurrent requests can't both pass a prior check.
            return false;
        }
    }

    public async Task<bool> DeleteAsync(Guid teamId, Guid projectId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        await db.Monitors
            .Where(m => m.TeamId == teamId && m.ProjectId == projectId)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.ProjectId, (Guid?)null), ct);
        var deleted = await db.Projects
            .Where(p => p.TeamId == teamId && p.Id == projectId)
            .ExecuteDeleteAsync(ct);

        await transaction.CommitAsync(ct);
        return deleted > 0;
    }
}
