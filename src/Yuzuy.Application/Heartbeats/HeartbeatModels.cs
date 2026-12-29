using Yuzuy.Application.Common;

namespace Yuzuy.Application.Heartbeats;

public sealed record CreateHeartbeatRequest(Guid? ProjectId, string? Name, int? PeriodSeconds, int? GraceSeconds);

public sealed class UpdateHeartbeatRequest
{
    public Optional<Guid?> ProjectId { get; init; }

    public Optional<string> Name { get; init; }

    public Optional<int?> PeriodSeconds { get; init; }

    public Optional<int?> GraceSeconds { get; init; }

    public Optional<bool?> IsPaused { get; init; }
}

/// <summary><c>NextPingDueAt</c> is null unless the heartbeat is up: only then is there a deadline to meet.</summary>
public sealed record HeartbeatSummary(
    Guid MonitorId,
    Guid? ProjectId,
    string Name,
    int PeriodSeconds,
    int GraceSeconds,
    string Status,
    bool IsPaused,
    DateTimeOffset? LastPingAt,
    DateTimeOffset? NextPingDueAt,
    DateTimeOffset CreatedAt);

public sealed record HeartbeatListResponse(IReadOnlyList<HeartbeatSummary> Heartbeats);

/// <summary>
/// <c>PingPath</c> is relative to the API and null when the stored token can't be decrypted: rotating it gives a new
/// one. It is a credential, so listings leave it out and read-only access tokens get null too.
/// </summary>
public sealed record HeartbeatDetail(
    Guid MonitorId,
    Guid? ProjectId,
    string Name,
    int PeriodSeconds,
    int GraceSeconds,
    string Status,
    bool IsPaused,
    DateTimeOffset? LastPingAt,
    DateTimeOffset? NextPingDueAt,
    DateTimeOffset CreatedAt,
    string? PingPath)
{
    // A record prints every property by default.
    public override string ToString() => $"HeartbeatDetail {{ MonitorId = {MonitorId} }}";
}

public sealed record HeartbeatEvent(long EventId, DateTimeOffset OccurredAt, string Status, string? ErrorSummary);

public sealed record HeartbeatEventListResponse(IReadOnlyList<HeartbeatEvent> Events);
