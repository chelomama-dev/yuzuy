using System.Text.Json;
using Yuzuy.Application.Common;
using Yuzuy.Application.Monitors;
using Yuzuy.Domain.Incidents;

namespace Yuzuy.Application.Incidents;

public sealed record IncidentAcknowledgerResponse(Guid UserId, string? DisplayName);

public sealed record ResponseSnapshotResponse(
    DateTimeOffset CapturedAt,
    int? HttpStatusCode,
    IReadOnlyDictionary<string, string> Headers,
    string Body,
    bool BodyTruncated);

public sealed record IncidentSummaryResponse(
    Guid IncidentId,
    Guid MonitorId,
    string MonitorName,
    string MonitorKind,
    string Status,
    string Severity,
    string? ErrorSummary,
    DateTimeOffset StartedAt,
    DateTimeOffset? ResolvedAt,
    DateTimeOffset? AcknowledgedAt,
    IncidentAcknowledgerResponse? AcknowledgedBy);

public sealed record IncidentListResponse(IReadOnlyList<IncidentSummaryResponse> Incidents);

/// <summary><c>MonitorUrl</c> is empty, never null, for heartbeats: published apps require it.</summary>
public sealed record IncidentDetailResponse(
    Guid IncidentId,
    Guid MonitorId,
    string MonitorName,
    string MonitorKind,
    string MonitorUrl,
    string Status,
    string Severity,
    string? ErrorSummary,
    DateTimeOffset StartedAt,
    DateTimeOffset? ResolvedAt,
    DateTimeOffset? AcknowledgedAt,
    IncidentAcknowledgerResponse? AcknowledgedBy,
    ResponseSnapshotResponse? LastOkSnapshot,
    ResponseSnapshotResponse? FailureSnapshot);

internal static class IncidentMappings
{
    public static string ToApi(IncidentStatus status) => status switch
    {
        IncidentStatus.Open => "open",
        IncidentStatus.Resolved => "resolved",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
    };

    public static bool TryParseStatus(string value, out IncidentStatus status)
    {
        switch (value.Trim().ToLowerInvariant())
        {
            case "open":
                status = IncidentStatus.Open;
                return true;
            case "resolved":
                status = IncidentStatus.Resolved;
                return true;
            default:
                status = default;
                return false;
        }
    }

    public static IncidentSummaryResponse ToSummary(IncidentListItem item) => new(
        item.Id,
        item.MonitorId,
        item.MonitorName,
        MonitorEnums.ToApi(item.MonitorKind),
        ToApi(item.Status),
        MonitorEnums.ToApi(item.Severity),
        item.ErrorSummary,
        item.StartedAtUtc,
        item.ResolvedAtUtc,
        item.AcknowledgedAtUtc,
        item.AcknowledgedByUserId is { } userId
            ? new IncidentAcknowledgerResponse(userId, item.AcknowledgedByDisplayName)
            : null);

    public static IncidentDetailResponse ToDetail(IncidentDetailItem item) => new(
        item.Id,
        item.MonitorId,
        item.MonitorName,
        MonitorEnums.ToApi(item.MonitorKind),
        item.MonitorUrl,
        ToApi(item.Status),
        MonitorEnums.ToApi(item.Severity),
        item.ErrorSummary,
        item.StartedAtUtc,
        item.ResolvedAtUtc,
        item.AcknowledgedAtUtc,
        item.AcknowledgedByUserId is { } userId
            ? new IncidentAcknowledgerResponse(userId, item.AcknowledgedByDisplayName)
            : null,
        item.LastOkSnapshot is { } ok ? ToSnapshot(ok) : null,
        item.FailureSnapshot is { } fail ? ToSnapshot(fail) : null);

    private static ResponseSnapshotResponse ToSnapshot(ResponseSnapshot snapshot)
    {
        IReadOnlyDictionary<string, string> headers;
        try
        {
            headers = JsonSerializer.Deserialize<Dictionary<string, string>>(snapshot.HeadersJson)
                ?? new Dictionary<string, string>();
        }
        catch (JsonException)
        {
            headers = new Dictionary<string, string>();
        }

        return new ResponseSnapshotResponse(
            snapshot.CapturedAtUtc,
            snapshot.HttpStatusCode,
            headers,
            snapshot.Body,
            snapshot.BodyTruncated);
    }
}
