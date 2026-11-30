using Yuzuy.Application.Checks;
using Yuzuy.Domain.Monitors;

namespace Yuzuy.Application.Common;

public interface ICheckStore
{
    /// <summary>
    /// Leases up to <paramref name="max"/> due, non-paused monitors until <paramref name="leaseUntilUtc"/>, so no
    /// other worker replica picks them up.
    /// </summary>
    Task<IReadOnlyList<MonitorRef>> ClaimDueAsync(
        int max,
        DateTimeOffset nowUtc,
        DateTimeOffset leaseUntilUtc,
        CancellationToken ct);

    /// <summary>The monitor with its assertions, read-only.</summary>
    Task<Monitor?> GetForCheckAsync(MonitorRef monitor, CancellationToken ct);

    /// <summary>
    /// Saves the result and the monitor's new current state in one transaction. A paused monitor stays paused.
    /// When <paramref name="nextRunAtUtc"/> is set, also reschedules the monitor and releases its lease.
    /// </summary>
    /// <returns>False when the monitor was deleted meanwhile; nothing is saved.</returns>
    Task<bool> TryRecordAsync(
        CheckResult result,
        CheckOutcome outcome,
        DateTimeOffset? nextRunAtUtc,
        CancellationToken ct);

    /// <summary>Gives the lease back without a result.</summary>
    Task RescheduleAsync(MonitorRef monitor, DateTimeOffset nextRunAtUtc, CancellationToken ct);
}

public sealed record MonitorRef(Guid TeamId, Guid MonitorId);
