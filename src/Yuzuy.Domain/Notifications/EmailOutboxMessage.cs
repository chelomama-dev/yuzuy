namespace Yuzuy.Domain.Notifications;

/// <summary>
/// One alert email waiting to be sent to one user (ADR 0009). Written in the same transaction as the incident change
/// that caused it and deleted once sent, rejected, or expired. It stores the alert, not the email: the address,
/// time zone and preference are read when it is sent, so a user who opts out or leaves the team gets nothing.
/// </summary>
public sealed class EmailOutboxMessage
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public Guid UserId { get; init; }

    public Guid TeamId { get; init; }

    public Guid MonitorId { get; init; }

    public Guid? IncidentId { get; init; }

    /// <summary>Alert type key, as in push: <c>incident_opened</c>, <c>incident_escalated</c>, ...</summary>
    public required string AlertType { get; init; }

    public required string MonitorName { get; init; }

    public string? Severity { get; init; }

    public string? ErrorSummary { get; init; }

    public int? SslDaysRemaining { get; init; }

    public DateTimeOffset OccurredAtUtc { get; init; }

    public DateTimeOffset CreatedAtUtc { get; init; }

    public int Attempts { get; set; }

    public DateTimeOffset NextAttemptAtUtc { get; set; }

    public DateTimeOffset? LockedUntilUtc { get; set; }
}
