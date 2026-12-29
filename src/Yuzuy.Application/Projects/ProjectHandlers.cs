using System.Diagnostics.CodeAnalysis;
using Yuzuy.Application.Common;
using Yuzuy.Application.Monitors;
using Yuzuy.Domain.Monitors;
using Yuzuy.Domain.Projects;

namespace Yuzuy.Application.Projects;

internal static class ProjectRules
{
    public static AppError DuplicateName() => AppError.Conflict(UserMessages.ProjectNameTaken);

    public static AppError NotFound(Guid projectId) => AppError.NotFound($"Project {projectId} was not found.");

    public static bool TryNormalizeName(
        string? name,
        [NotNullWhen(true)] out string? normalized,
        [NotNullWhen(false)] out AppError? error)
    {
        normalized = name?.Trim();
        if (normalized is { Length: >= 1 and <= 80 })
        {
            error = null;
            return true;
        }

        error = AppError.Validation("name", "Project name must be between 1 and 80 characters.");
        return false;
    }
}

public sealed class ListProjectsHandler(IProjectRepository projects)
{
    public async Task<ProjectListResponse> HandleAsync(Guid teamId, CancellationToken ct) =>
        new(await projects.ListAsync(teamId, ct));
}

public sealed class CreateProjectHandler(IProjectRepository projects, ILimitLock limitLock, TimeProvider clock)
{
    public async Task<Result<ProjectResponse>> HandleAsync(Guid teamId, string? name, CancellationToken ct)
    {
        if (!ProjectRules.TryNormalizeName(name, out var normalized, out var error))
        {
            return Result<ProjectResponse>.Failure(error);
        }

        return await limitLock.RunAsync(teamId, async () =>
        {
            if (await projects.CountAsync(teamId, ct) >= FreePlanLimits.MaxProjectsPerTeam)
            {
                return Result<ProjectResponse>.Failure(
                    AppError.Conflict(UserMessages.TeamProjectLimit(FreePlanLimits.MaxProjectsPerTeam)));
            }

            var project = new Project { TeamId = teamId, Name = normalized, CreatedAtUtc = clock.GetUtcNow() };
            projects.Add(project);

            return await projects.TrySaveChangesAsync(ct)
                ? Result<ProjectResponse>.Success(new ProjectResponse(project.Id, project.Name, 0, 0, project.CreatedAtUtc))
                : Result<ProjectResponse>.Failure(ProjectRules.DuplicateName());
        }, ct);
    }
}

public sealed class RenameProjectHandler(IProjectRepository projects)
{
    public async Task<Result<ProjectResponse>> HandleAsync(Guid teamId, Guid projectId, string? name, CancellationToken ct)
    {
        var project = await projects.GetAsync(teamId, projectId, ct);
        if (project is null)
        {
            return Result<ProjectResponse>.Failure(ProjectRules.NotFound(projectId));
        }

        if (!ProjectRules.TryNormalizeName(name, out var normalized, out var error))
        {
            return Result<ProjectResponse>.Failure(error);
        }

        project.Name = normalized;
        if (!await projects.TrySaveChangesAsync(ct))
        {
            return Result<ProjectResponse>.Failure(ProjectRules.DuplicateName());
        }

        var monitorCount = await projects.CountMonitorsAsync(teamId, projectId, MonitorKind.Http, ct);
        var heartbeatCount = await projects.CountMonitorsAsync(teamId, projectId, MonitorKind.Heartbeat, ct);
        return Result<ProjectResponse>.Success(
            new ProjectResponse(project.Id, project.Name, monitorCount, heartbeatCount, project.CreatedAtUtc));
    }
}

public sealed class DeleteProjectHandler(IProjectRepository projects)
{
    public async Task<Result> HandleAsync(Guid teamId, Guid projectId, CancellationToken ct) =>
        await projects.DeleteAsync(teamId, projectId, ct)
            ? Result.Success()
            : Result.Failure(ProjectRules.NotFound(projectId));
}
