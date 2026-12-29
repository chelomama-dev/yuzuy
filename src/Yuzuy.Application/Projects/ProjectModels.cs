namespace Yuzuy.Application.Projects;

/// <summary><c>MonitorCount</c> leaves heartbeats out, like the monitor list.</summary>
public sealed record ProjectResponse(
    Guid ProjectId,
    string Name,
    int MonitorCount,
    int HeartbeatCount,
    DateTimeOffset CreatedAt);

public sealed record ProjectListResponse(IReadOnlyList<ProjectResponse> Projects);
