namespace Yuzuy.Application.Projects;

public sealed record ProjectResponse(Guid ProjectId, string Name, int MonitorCount, DateTimeOffset CreatedAt);

public sealed record ProjectListResponse(IReadOnlyList<ProjectResponse> Projects);
