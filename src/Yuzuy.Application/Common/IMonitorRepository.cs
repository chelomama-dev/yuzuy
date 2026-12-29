using Yuzuy.Application.Monitors;
using Yuzuy.Domain.Monitors;

namespace Yuzuy.Application.Common;

/// <summary>
/// HTTP monitors. Heartbeats have <see cref="IHeartbeatRepository"/> and their own routes, because the apps already
/// published expect every monitor to have a URL.
/// </summary>
public interface IMonitorRepository
{
    Task<IReadOnlyList<MonitorListItem>> ListAsync(
        Guid teamId,
        Guid? projectId,
        MonitorStatus? status,
        CancellationToken ct);

    /// <summary>The monitor with its assertions, tracked for changes.</summary>
    Task<Monitor?> GetAsync(Guid teamId, Guid monitorId, CancellationToken ct);

    Task<bool> ExistsAsync(Guid teamId, Guid monitorId, CancellationToken ct);

    /// <summary>All the team's monitors, paused ones and heartbeats included.</summary>
    Task<int> CountAsync(Guid teamId, CancellationToken ct);

    void Add(Monitor monitor);

    Task SaveChangesAsync(CancellationToken ct);

    /// <summary>False when the monitor doesn't exist.</summary>
    Task<bool> DeleteAsync(Guid teamId, Guid monitorId, CancellationToken ct);

    /// <summary>Percentage of checks since <paramref name="sinceUtc"/> that weren't down, for monitors that have any.</summary>
    Task<IReadOnlyDictionary<Guid, double>> GetUptimeAsync(
        Guid teamId,
        IReadOnlyCollection<Guid> monitorIds,
        DateTimeOffset sinceUtc,
        CancellationToken ct);

    Task<IReadOnlyList<CheckResult>> ListChecksAsync(Guid teamId, Guid monitorId, int limit, CancellationToken ct);
}
