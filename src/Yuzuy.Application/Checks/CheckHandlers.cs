using Yuzuy.Application.Common;
using Yuzuy.Application.Me;
using Yuzuy.Application.Monitors;
using Yuzuy.Domain.Monitors;

namespace Yuzuy.Application.Checks;

internal static class CheckMappings
{
    public static CheckResultResponse ToResponse(CheckResult c) => new(
        c.Id,
        c.MonitorId,
        c.ExecutedAtUtc,
        MonitorEnums.ToApi(c.Status),
        c.HttpStatusCode,
        c.DnsMs,
        c.TcpMs,
        c.TlsMs,
        c.TtfbMs,
        c.TotalMs,
        c.SslDaysRemaining,
        c.ErrorSummary);
}

public sealed class CheckNowHandler(
    CheckExecutor executor,
    IMonitorRepository monitors,
    UserSyncService userSync,
    IUserRepository users,
    TimeProvider clock)
{
    public static readonly AppError DailyLimitReached = AppError.TooManyRequests(
        $"Has alcanzado el límite de {FreePlanLimits.MaxManualChecksPerUserPerDay} comprobaciones manuales al día. " +
        "Se renueva a las 00:00 UTC.");

    public async Task<Result<CheckResultResponse>> HandleAsync(
        CallerIdentity caller,
        Guid teamId,
        Guid monitorId,
        CancellationToken ct)
    {
        // A missing monitor doesn't use up the allowance.
        if (!await monitors.ExistsAsync(teamId, monitorId, ct))
        {
            return Result<CheckResultResponse>.Failure(MonitorRules.NotFound(monitorId));
        }

        var user = await userSync.EnsureUserAsync(caller, ct);
        var todayUtc = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        if (!await users.TryUseManualCheckAsync(user.Id, todayUtc, FreePlanLimits.MaxManualChecksPerUserPerDay, ct))
        {
            return Result<CheckResultResponse>.Failure(DailyLimitReached);
        }

        var result = await executor.CheckNowAsync(new MonitorRef(teamId, monitorId), ct);
        return result is null
            ? Result<CheckResultResponse>.Failure(MonitorRules.NotFound(monitorId))
            : Result<CheckResultResponse>.Success(CheckMappings.ToResponse(result));
    }
}

public sealed class ListChecksHandler(IMonitorRepository monitors)
{
    public const int DefaultLimit = 50;
    public const int MaxLimit = 200;

    public async Task<Result<CheckListResponse>> HandleAsync(
        Guid teamId,
        Guid monitorId,
        int? limit,
        CancellationToken ct)
    {
        if (!await monitors.ExistsAsync(teamId, monitorId, ct))
        {
            return Result<CheckListResponse>.Failure(MonitorRules.NotFound(monitorId));
        }

        if (limit is < 1 or > MaxLimit)
        {
            return Result<CheckListResponse>.Failure(
                AppError.Validation("limit", $"Limit must be between 1 and {MaxLimit}."));
        }

        var checks = await monitors.ListChecksAsync(teamId, monitorId, limit ?? DefaultLimit, ct);
        return Result<CheckListResponse>.Success(new CheckListResponse(checks.Select(CheckMappings.ToResponse).ToList()));
    }
}
