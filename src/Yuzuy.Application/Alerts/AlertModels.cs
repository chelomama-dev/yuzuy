using Yuzuy.Domain.Monitors;

namespace Yuzuy.Application.Alerts;

public enum AlertEventType
{
    IncidentOpened,
    IncidentEscalated,
    IncidentResolved,
    SslExpiring,

    /// <summary>Push only, and only for members in Spain.</summary>
    BlockedInSpain
}

public sealed record AlertEvent(
    AlertEventType Type,
    Guid TeamId,
    Guid MonitorId,
    string MonitorName,
    Guid? IncidentId = null,
    MonitorStatus? Severity = null,
    string? ErrorSummary = null,
    int? SslDaysRemaining = null,
    IReadOnlyList<string>? BlockedBy = null)
{
    public string TypeKey => Type switch
    {
        AlertEventType.IncidentOpened => "incident_opened",
        AlertEventType.IncidentEscalated => "incident_escalated",
        AlertEventType.IncidentResolved => "incident_resolved",
        AlertEventType.SslExpiring => "ssl_expiring",
        AlertEventType.BlockedInSpain => "blocked_in_spain",
        _ => throw new ArgumentOutOfRangeException(nameof(Type), Type, null)
    };
}

public sealed record PushNotificationMessage(
    string Title,
    string Body,
    IReadOnlyDictionary<string, string> Data);

public enum PushSendStatus
{
    Sent,
    InvalidToken,
    Failed
}

public sealed record RecipientDevice(Guid InstallationId, string Platform, string PushToken);

public sealed record TeamAlertRecipient(
    Guid UserId,
    string? TimeZone,
    string? Language,
    string? QuietHoursStart,
    string? QuietHoursEnd,
    IReadOnlyList<RecipientDevice> Devices);
