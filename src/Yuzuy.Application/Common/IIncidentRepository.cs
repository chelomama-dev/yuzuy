using Yuzuy.Domain.Incidents;
using Yuzuy.Domain.Monitors;

namespace Yuzuy.Application.Common;

public interface IIncidentRepository
{
    Task<IReadOnlyList<IncidentListItem>> ListAsync(
        Guid teamId,
        Guid? monitorId,
        IncidentStatus? status,
        int limit,
        CancellationToken ct);

    Task<IncidentDetailItem?> GetDetailAsync(Guid teamId, Guid incidentId, CancellationToken ct);

    Task<Incident?> GetForUpdateAsync(Guid teamId, Guid incidentId, CancellationToken ct);

    Task SaveChangesAsync(CancellationToken ct);
}

public sealed record IncidentListItem(
    Guid Id,
    Guid MonitorId,
    string MonitorName,
    MonitorKind MonitorKind,
    IncidentStatus Status,
    MonitorStatus Severity,
    string? ErrorSummary,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? ResolvedAtUtc,
    DateTimeOffset? AcknowledgedAtUtc,
    Guid? AcknowledgedByUserId,
    string? AcknowledgedByDisplayName);

public sealed record IncidentDetailItem(
    Guid Id,
    Guid MonitorId,
    string MonitorName,
    MonitorKind MonitorKind,
    string MonitorUrl,
    IncidentStatus Status,
    MonitorStatus Severity,
    string? ErrorSummary,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? ResolvedAtUtc,
    DateTimeOffset? AcknowledgedAtUtc,
    Guid? AcknowledgedByUserId,
    string? AcknowledgedByDisplayName,
    ResponseSnapshot? LastOkSnapshot,
    ResponseSnapshot? FailureSnapshot);
