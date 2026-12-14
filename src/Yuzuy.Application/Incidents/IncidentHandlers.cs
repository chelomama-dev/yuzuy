using Yuzuy.Application.Common;
using Yuzuy.Application.Me;
using Yuzuy.Domain.Incidents;

namespace Yuzuy.Application.Incidents;

public static class IncidentRules
{
    public const int DefaultLimit = 50;
    public const int MaxLimit = 100;

    public static AppError NotFound(Guid incidentId) =>
        AppError.NotFound($"Incident {incidentId} was not found.");
}

public sealed class ListIncidentsHandler(IIncidentRepository incidents)
{
    public async Task<Result<IncidentListResponse>> HandleAsync(
        Guid teamId,
        Guid? monitorId,
        string? status,
        int? limit,
        CancellationToken ct)
    {
        IncidentStatus? parsedStatus = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!IncidentMappings.TryParseStatus(status, out var parsed))
            {
                return Result<IncidentListResponse>.Failure(
                    AppError.Validation("status", "Status must be 'open' or 'resolved'."));
            }

            parsedStatus = parsed;
        }

        if (limit is < 1 or > IncidentRules.MaxLimit)
        {
            return Result<IncidentListResponse>.Failure(
                AppError.Validation("limit", $"Limit must be between 1 and {IncidentRules.MaxLimit}."));
        }

        var items = await incidents.ListAsync(
            teamId,
            monitorId,
            parsedStatus,
            limit ?? IncidentRules.DefaultLimit,
            ct);

        return Result<IncidentListResponse>.Success(
            new IncidentListResponse(items.Select(IncidentMappings.ToSummary).ToList()));
    }
}

public sealed class GetIncidentHandler(IIncidentRepository incidents)
{
    public async Task<Result<IncidentDetailResponse>> HandleAsync(
        Guid teamId,
        Guid incidentId,
        CancellationToken ct)
    {
        var item = await incidents.GetDetailAsync(teamId, incidentId, ct);
        return item is null
            ? Result<IncidentDetailResponse>.Failure(IncidentRules.NotFound(incidentId))
            : Result<IncidentDetailResponse>.Success(IncidentMappings.ToDetail(item));
    }
}

public sealed class AcknowledgeIncidentHandler(
    IIncidentRepository incidents,
    UserSyncService userSync,
    TimeProvider clock)
{
    public async Task<Result<IncidentDetailResponse>> HandleAsync(
        CallerIdentity caller,
        Guid teamId,
        Guid incidentId,
        CancellationToken ct)
    {
        var user = await userSync.EnsureUserAsync(caller, ct);
        var incident = await incidents.GetForUpdateAsync(teamId, incidentId, ct);
        if (incident is null)
        {
            return Result<IncidentDetailResponse>.Failure(IncidentRules.NotFound(incidentId));
        }

        var wasAlreadyAcknowledged = incident.AcknowledgedAtUtc is not null;
        if (!incident.TryAcknowledge(user.Id, clock.GetUtcNow()))
        {
            return Result<IncidentDetailResponse>.Failure(
                AppError.Conflict(UserMessages.IncidentAlreadyResolved));
        }

        if (!wasAlreadyAcknowledged)
        {
            await incidents.SaveChangesAsync(ct);
        }

        var detail = await incidents.GetDetailAsync(teamId, incidentId, ct);
        return detail is null
            ? Result<IncidentDetailResponse>.Failure(IncidentRules.NotFound(incidentId))
            : Result<IncidentDetailResponse>.Success(IncidentMappings.ToDetail(detail));
    }
}
