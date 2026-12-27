using Yuzuy.Application.Alerts;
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

    /// <summary>When the earliest non-paused monitor is due, leased or not; null when no monitor is active.</summary>
    Task<DateTimeOffset?> GetNextDueAtAsync(CancellationToken ct);

    /// <summary>The monitor with its assertions, read-only.</summary>
    Task<Monitor?> GetForCheckAsync(MonitorRef monitor, CancellationToken ct);

    /// <summary>
    /// Saves the result, updates the monitor's current state and last OK snapshot, and drives incident/SSL transitions
    /// in one transaction. A paused monitor stays paused. When <paramref name="nextRunAtUtc"/> is set, also
    /// reschedules the monitor and releases its lease. <paramref name="incidentErrorSummary"/> is the full error text;
    /// the check result has a short one.
    /// </summary>
    Task<RecordCheckResult> TryRecordAsync(
        CheckResult result,
        CheckOutcome outcome,
        string? incidentErrorSummary,
        DateTimeOffset? nextRunAtUtc,
        CancellationToken ct);

    /// <summary>Gives the lease back without a result.</summary>
    Task RescheduleAsync(MonitorRef monitor, DateTimeOffset nextRunAtUtc, CancellationToken ct);
}

public sealed record MonitorRef(Guid TeamId, Guid MonitorId);

public sealed record RecordCheckResult(bool Recorded, IReadOnlyList<AlertEvent> Alerts)
{
    public static readonly RecordCheckResult NotRecorded = new(false, []);
}
