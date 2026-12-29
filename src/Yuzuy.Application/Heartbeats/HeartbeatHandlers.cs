using Yuzuy.Application.Checks;
using Yuzuy.Application.Common;
using Yuzuy.Application.Monitors;
using Yuzuy.Domain.Monitors;

namespace Yuzuy.Application.Heartbeats;

public sealed class HeartbeatPresenter(ISecretProtector protector)
{
    public static HeartbeatSummary ToSummary(Monitor m) => new(
        m.Id,
        m.ProjectId,
        m.Name,
        m.IntervalSeconds,
        m.GraceSeconds,
        MonitorEnums.ToApi(m.Status),
        m.IsPaused,
        m.LastPingAtUtc,
        NextPingDueAt(m),
        m.CreatedAtUtc);

    public HeartbeatDetail ToDetail(Monitor m) => new(
        m.Id,
        m.ProjectId,
        m.Name,
        m.IntervalSeconds,
        m.GraceSeconds,
        MonitorEnums.ToApi(m.Status),
        m.IsPaused,
        m.LastPingAtUtc,
        NextPingDueAt(m),
        m.CreatedAtUtc,
        m.EncryptedPingToken is { } encrypted && protector.TryUnprotect(encrypted, out var token) ? $"/hb/{token}" : null);

    internal void SetNewToken(Monitor monitor)
    {
        var token = PingToken.Create();
        monitor.PingTokenHash = PingToken.Hash(token);
        monitor.EncryptedPingToken = protector.Protect(token);
    }

    private static DateTimeOffset? NextPingDueAt(Monitor m) =>
        m.Status == MonitorStatus.Up ? m.NextRunAtUtc : null;
}

public sealed class ListHeartbeatsHandler(IHeartbeatRepository heartbeats)
{
    public async Task<HeartbeatListResponse> HandleAsync(Guid teamId, Guid? projectId, CancellationToken ct) =>
        new((await heartbeats.ListAsync(teamId, projectId, ct)).Select(HeartbeatPresenter.ToSummary).ToList());
}

public sealed class GetHeartbeatHandler(IHeartbeatRepository heartbeats, HeartbeatPresenter presenter)
{
    public async Task<Result<HeartbeatDetail>> HandleAsync(Guid teamId, Guid monitorId, CancellationToken ct) =>
        await heartbeats.GetAsync(teamId, monitorId, ct) is { } monitor
            ? Result<HeartbeatDetail>.Success(presenter.ToDetail(monitor))
            : Result<HeartbeatDetail>.Failure(MonitorRules.NotFound(monitorId));
}

public sealed class CreateHeartbeatHandler(
    IMonitorRepository monitors,
    IProjectRepository projects,
    HeartbeatPresenter presenter,
    ILimitLock limitLock,
    TimeProvider clock)
{
    public const int DefaultGraceSeconds = 300;

    public async Task<Result<HeartbeatDetail>> HandleAsync(Guid teamId, CreateHeartbeatRequest request, CancellationToken ct)
    {
        var validator = new MonitorValidator();
        var now = clock.GetUtcNow();
        var monitor = new Monitor
        {
            TeamId = teamId,
            ProjectId = request.ProjectId,
            Kind = MonitorKind.Heartbeat,
            Name = validator.Name(request.Name),
            Url = string.Empty,
            HttpMethod = string.Empty,
            IntervalSeconds = validator.PeriodSeconds(request.PeriodSeconds),
            GraceSeconds = validator.GraceSeconds(request.GraceSeconds ?? DefaultGraceSeconds),
            NextRunAtUtc = Monitor.NoDeadline,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        if (request.ProjectId is { } projectId && !await projects.ExistsAsync(teamId, projectId, ct))
        {
            validator.Fail("projectId", "The project does not exist in this team.");
        }

        if (validator.HasErrors)
        {
            return Result<HeartbeatDetail>.Failure(validator.ToError());
        }

        // Before the lock: encrypting may call Key Vault.
        presenter.SetNewToken(monitor);

        return await limitLock.RunAsync(teamId, async () =>
        {
            if (await monitors.CountAsync(teamId, ct) >= FreePlanLimits.MaxMonitorsPerTeam)
            {
                return Result<HeartbeatDetail>.Failure(MonitorRules.TeamFull());
            }

            monitors.Add(monitor);
            await monitors.SaveChangesAsync(ct);
            return Result<HeartbeatDetail>.Success(presenter.ToDetail(monitor));
        }, ct);
    }
}

public sealed class UpdateHeartbeatHandler(
    IHeartbeatRepository heartbeats,
    IMonitorRepository monitors,
    IProjectRepository projects,
    HeartbeatPresenter presenter,
    TimeProvider clock)
{
    public async Task<Result<HeartbeatDetail>> HandleAsync(
        Guid teamId,
        Guid monitorId,
        UpdateHeartbeatRequest request,
        CancellationToken ct)
    {
        var monitor = await heartbeats.GetAsync(teamId, monitorId, ct);
        if (monitor is null)
        {
            return Result<HeartbeatDetail>.Failure(MonitorRules.NotFound(monitorId));
        }

        var validator = new MonitorValidator();
        var name = request.Name.HasValue ? validator.Name(request.Name.Value) : monitor.Name;
        var period = request.PeriodSeconds.HasValue ? validator.PeriodSeconds(request.PeriodSeconds.Value) : monitor.IntervalSeconds;
        var grace = request.GraceSeconds.HasValue ? validator.GraceSeconds(request.GraceSeconds.Value) : monitor.GraceSeconds;

        if (request.IsPaused is { HasValue: true, Value: null })
        {
            validator.Fail("isPaused", "isPaused must be true or false.");
        }

        if (request.ProjectId.Value is { } projectId && !await projects.ExistsAsync(teamId, projectId, ct))
        {
            validator.Fail("projectId", "The project does not exist in this team.");
        }

        if (validator.HasErrors)
        {
            return Result<HeartbeatDetail>.Failure(validator.ToError());
        }

        var now = clock.GetUtcNow();
        monitor.Name = name;
        monitor.UpdatedAtUtc = now;
        monitor.ChangePingSchedule(period, grace, now);

        if (request.ProjectId.HasValue)
        {
            monitor.ProjectId = request.ProjectId.Value;
        }

        if (request.IsPaused.Value is true && !monitor.IsPaused)
        {
            monitor.Pause();
        }
        else if (request.IsPaused.Value is false && monitor.IsPaused)
        {
            var last = await monitors.ListChecksAsync(teamId, monitorId, 1, ct);
            // Pings received while paused leave no result, and old results are pruned.
            var withoutResults = monitor.LastPingAtUtc is null ? MonitorStatus.Pending : MonitorStatus.Up;
            monitor.ResumeHeartbeat(last.Count > 0 ? last[0].Status : withoutResults, now);
        }

        await monitors.SaveChangesAsync(ct);
        return Result<HeartbeatDetail>.Success(presenter.ToDetail(monitor));
    }
}

/// <summary>Replaces the ping URL, for when it leaks. The old one stops working at once.</summary>
public sealed class RotatePingTokenHandler(
    IHeartbeatRepository heartbeats,
    IMonitorRepository monitors,
    HeartbeatPresenter presenter,
    TimeProvider clock)
{
    public async Task<Result<HeartbeatDetail>> HandleAsync(Guid teamId, Guid monitorId, CancellationToken ct)
    {
        var monitor = await heartbeats.GetAsync(teamId, monitorId, ct);
        if (monitor is null)
        {
            return Result<HeartbeatDetail>.Failure(MonitorRules.NotFound(monitorId));
        }

        presenter.SetNewToken(monitor);
        monitor.UpdatedAtUtc = clock.GetUtcNow();
        await monitors.SaveChangesAsync(ct);
        return Result<HeartbeatDetail>.Success(presenter.ToDetail(monitor));
    }
}

public sealed class DeleteHeartbeatHandler(IHeartbeatRepository heartbeats)
{
    public async Task<Result> HandleAsync(Guid teamId, Guid monitorId, CancellationToken ct) =>
        await heartbeats.DeleteAsync(teamId, monitorId, ct)
            ? Result.Success()
            : Result.Failure(MonitorRules.NotFound(monitorId));
}

/// <summary>Pings, reported failures and missed deadlines, newest first.</summary>
public sealed class ListHeartbeatEventsHandler(IHeartbeatRepository heartbeats, IMonitorRepository monitors)
{
    public async Task<Result<HeartbeatEventListResponse>> HandleAsync(
        Guid teamId,
        Guid monitorId,
        int? limit,
        CancellationToken ct)
    {
        if (!await heartbeats.ExistsAsync(teamId, monitorId, ct))
        {
            return Result<HeartbeatEventListResponse>.Failure(MonitorRules.NotFound(monitorId));
        }

        if (limit is < 1 or > ListChecksHandler.MaxLimit)
        {
            return Result<HeartbeatEventListResponse>.Failure(
                AppError.Validation("limit", $"Limit must be between 1 and {ListChecksHandler.MaxLimit}."));
        }

        var results = await monitors.ListChecksAsync(teamId, monitorId, limit ?? ListChecksHandler.DefaultLimit, ct);
        return Result<HeartbeatEventListResponse>.Success(new HeartbeatEventListResponse(results
            .Select(r => new HeartbeatEvent(r.Id, r.ExecutedAtUtc, MonitorEnums.ToApi(r.Status), r.ErrorSummary))
            .ToList()));
    }
}
