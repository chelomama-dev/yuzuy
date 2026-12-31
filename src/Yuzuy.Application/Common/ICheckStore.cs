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
    /// the check result has a short one. <paramref name="heartbeat"/> says what a heartbeat's result comes from; null
    /// for HTTP checks. A <see cref="HeartbeatSignal.Missed"/> is only recorded while the deadline has still passed,
    /// so a ping that arrives after the worker claimed the monitor wins. <paramref name="spainBlock"/> is null when the
    /// caller doesn't follow the block list; what is stored then stays.
    /// </summary>
    Task<RecordCheckResult> TryRecordAsync(
        CheckResult result,
        CheckOutcome outcome,
        string? incidentErrorSummary,
        DateTimeOffset? nextRunAtUtc,
        HeartbeatSignal? heartbeat,
        SpainBlockUpdate? spainBlock,
        CancellationToken ct);

    /// <summary>Gives the lease back without a result. A heartbeat keeps its deadline if it is later.</summary>
    Task RescheduleAsync(MonitorRef monitor, DateTimeOffset nextRunAtUtc, CancellationToken ct);
}

public enum HeartbeatSignal
{
    /// <summary>The job called, to report success or failure.</summary>
    Ping,

    /// <summary>The deadline passed without a call.</summary>
    Missed
}

public sealed record MonitorRef(Guid TeamId, Guid MonitorId);

public sealed record RecordCheckResult(bool Recorded, IReadOnlyList<AlertEvent> Alerts)
{
    public static readonly RecordCheckResult NotRecorded = new(false, []);
}
