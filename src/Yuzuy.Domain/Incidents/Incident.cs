using Yuzuy.Domain.Monitors;

namespace Yuzuy.Domain.Incidents;

public sealed class Incident
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public Guid TeamId { get; init; }

    public Guid MonitorId { get; init; }

    public IncidentStatus Status { get; private set; } = IncidentStatus.Open;

    public MonitorStatus Severity { get; private set; }

    public string? ErrorSummary { get; private set; }

    public DateTimeOffset StartedAtUtc { get; init; }

    public DateTimeOffset? ResolvedAtUtc { get; private set; }

    public DateTimeOffset? AcknowledgedAtUtc { get; private set; }

    public Guid? AcknowledgedByUserId { get; private set; }

    public ResponseSnapshot? LastOkSnapshot { get; private set; }

    public ResponseSnapshot? FailureSnapshot { get; private set; }

    public static Incident Open(
        Guid teamId,
        Guid monitorId,
        MonitorStatus severity,
        string? errorSummary,
        DateTimeOffset startedAtUtc,
        ResponseSnapshot? lastOkSnapshot,
        ResponseSnapshot? failureSnapshot)
    {
        if (severity is not (MonitorStatus.Degraded or MonitorStatus.Down))
        {
            throw new ArgumentOutOfRangeException(nameof(severity), severity, "Incident severity must be Degraded or Down.");
        }

        return new Incident
        {
            TeamId = teamId,
            MonitorId = monitorId,
            Status = IncidentStatus.Open,
            Severity = severity,
            ErrorSummary = errorSummary,
            StartedAtUtc = startedAtUtc,
            LastOkSnapshot = lastOkSnapshot?.Clone(),
            FailureSnapshot = failureSnapshot?.Clone()
        };
    }

    /// <summary>
    /// Escalates an open degraded incident to down, updating the failure snapshot and error summary.
    /// Returns true if an escalation occurred.
    /// </summary>
    public bool EscalateToDown(string? errorSummary, ResponseSnapshot? failureSnapshot)
    {
        if (Status != IncidentStatus.Open || Severity != MonitorStatus.Degraded)
        {
            return false;
        }

        Severity = MonitorStatus.Down;
        ErrorSummary = errorSummary;
        FailureSnapshot = failureSnapshot?.Clone();
        return true;
    }

    /// <summary>Resolves an open incident. Returns true if it transitioned from Open to Resolved.</summary>
    public bool Resolve(DateTimeOffset resolvedAtUtc)
    {
        if (Status != IncidentStatus.Open)
        {
            return false;
        }

        Status = IncidentStatus.Resolved;
        ResolvedAtUtc = resolvedAtUtc;
        return true;
    }

    /// <summary>
    /// Acknowledges an open incident. Idempotent when already acknowledged; returns false if the incident is resolved.
    /// </summary>
    public bool TryAcknowledge(Guid userId, DateTimeOffset acknowledgedAtUtc)
    {
        if (Status == IncidentStatus.Resolved)
        {
            return false;
        }

        if (AcknowledgedAtUtc is not null)
        {
            return true;
        }

        AcknowledgedAtUtc = acknowledgedAtUtc;
        AcknowledgedByUserId = userId;
        return true;
    }
}
