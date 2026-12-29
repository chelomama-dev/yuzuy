using Yuzuy.Application.Projects;
using Yuzuy.Domain.Monitors;
using Yuzuy.Domain.Projects;

namespace Yuzuy.Application.Common;

public interface IProjectRepository
{
    Task<IReadOnlyList<ProjectResponse>> ListAsync(Guid teamId, CancellationToken ct);

    Task<Project?> GetAsync(Guid teamId, Guid projectId, CancellationToken ct);

    Task<bool> ExistsAsync(Guid teamId, Guid projectId, CancellationToken ct);

    Task<int> CountAsync(Guid teamId, CancellationToken ct);

    Task<int> CountMonitorsAsync(Guid teamId, Guid projectId, MonitorKind kind, CancellationToken ct);

    void Add(Project project);

    /// <summary>False when the team already has a project with that name.</summary>
    Task<bool> TrySaveChangesAsync(CancellationToken ct);

    /// <summary>Unassigns the project's monitors and deletes it. False when it doesn't exist.</summary>
    Task<bool> DeleteAsync(Guid teamId, Guid projectId, CancellationToken ct);
}
