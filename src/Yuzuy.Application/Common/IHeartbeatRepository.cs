using Yuzuy.Domain.Incidents;
using Yuzuy.Domain.Monitors;

namespace Yuzuy.Application.Common;

/// <summary>Monitors of kind <see cref="MonitorKind.Heartbeat"/>.</summary>
public interface IHeartbeatRepository
{
    Task<IReadOnlyList<Monitor>> ListAsync(Guid teamId, Guid? projectId, CancellationToken ct);

    /// <summary>Tracked for changes.</summary>
    Task<Monitor?> GetAsync(Guid teamId, Guid monitorId, CancellationToken ct);

    Task<bool> ExistsAsync(Guid teamId, Guid monitorId, CancellationToken ct);

    /// <summary>False when the heartbeat doesn't exist.</summary>
    Task<bool> DeleteAsync(Guid teamId, Guid monitorId, CancellationToken ct);

    Task<PingTarget?> FindByTokenHashAsync(byte[] tokenHash, CancellationToken ct);

    /// <summary>When the results since <paramref name="sinceUtc"/> were recorded.</summary>
    Task<IReadOnlyList<DateTimeOffset>> ListResultTimesAsync(
        Guid teamId,
        Guid monitorId,
        DateTimeOffset sinceUtc,
        CancellationToken ct);

    /// <summary>Tracked for changes; null when none is open.</summary>
    Task<Incident?> GetOpenIncidentAsync(Guid teamId, Guid monitorId, CancellationToken ct);

    /// <summary>
    /// Takes a ping without adding a result. False when the monitor is active and its status is no longer
    /// <paramref name="status"/>, so the ping has to be recorded.
    /// </summary>
    Task<bool> TryExtendAsync(
        Guid teamId,
        Guid monitorId,
        MonitorStatus status,
        DateTimeOffset pingAtUtc,
        DateTimeOffset nextDeadlineUtc,
        CancellationToken ct);
}

public sealed record PingTarget(
    Guid TeamId,
    Guid MonitorId,
    MonitorStatus Status,
    bool IsPaused,
    int PeriodSeconds,
    int GraceSeconds);
