using Yuzuy.Application.Common;
using Yuzuy.Domain.Monitors;

namespace Yuzuy.Application.Monitors;

internal static class MonitorRules
{
    public static readonly TimeSpan UptimeWindow = TimeSpan.FromHours(24);

    public static AppError NotFound(Guid monitorId) => AppError.NotFound($"Monitor {monitorId} was not found.");

    public static AppError TeamFull() =>
        AppError.Conflict(UserMessages.TeamMonitorLimit(FreePlanLimits.MaxMonitorsPerTeam));
}

/// <summary>Builds monitor responses; the only place that decides what leaves the backend.</summary>
public sealed class MonitorPresenter(IMonitorRepository monitors, TimeProvider clock)
{
    public async Task<MonitorListResponse> ToListAsync(
        Guid teamId,
        IReadOnlyList<MonitorListItem> items,
        CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var uptime = await monitors.GetUptimeAsync(
            teamId, items.Select(i => i.Id).ToList(), now - MonitorRules.UptimeWindow, ct);

        return new MonitorListResponse(items.Select(i => new MonitorSummary(
            i.Id,
            i.ProjectId,
            i.Name,
            i.Url,
            i.HttpMethod,
            i.IntervalSeconds,
            i.TimeoutMs,
            MonitorEnums.ToApi(i.Status),
            i.IsPaused,
            i.LastCheckedAtUtc,
            i.LastTotalMs,
            uptime.TryGetValue(i.Id, out var percent) ? percent : null,
            Monitor.DaysUntil(i.SslExpiresAtUtc, now),
            i.CreatedAtUtc,
            Monitor.CurrentBlockedInSpainBy(i.BlockedInSpainBy, i.BlockedInSpainSeenAtUtc, now))).ToList());
    }

    public async Task<MonitorDetail> ToDetailAsync(Monitor monitor, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var uptime = await monitors.GetUptimeAsync(
            monitor.TeamId, [monitor.Id], now - MonitorRules.UptimeWindow, ct);

        return new MonitorDetail(
            monitor.Id,
            monitor.ProjectId,
            monitor.Name,
            monitor.Url,
            monitor.HttpMethod,
            MonitorSecrets.GetHeaderNames(monitor),
            monitor.HasBody,
            monitor.IntervalSeconds,
            monitor.TimeoutMs,
            MonitorEnums.ToApi(monitor.Status),
            monitor.IsPaused,
            monitor.LastCheckedAtUtc,
            monitor.LastTotalMs,
            uptime.TryGetValue(monitor.Id, out var percent) ? percent : null,
            Monitor.DaysUntil(monitor.SslExpiresAtUtc, now),
            monitor.SslIssuer,
            monitor.SslExpiresAtUtc,
            monitor.Assertions.OrderBy(a => a.Position).Select(a => new AssertionResponse(
                a.Id,
                MonitorEnums.ToApi(a.Type),
                a.Target,
                MonitorEnums.ToApi(a.Operator),
                a.ExpectedValue,
                MonitorEnums.ToApi(a.Severity))).ToList(),
            monitor.CreatedAtUtc,
            Monitor.CurrentBlockedInSpainBy(monitor.BlockedInSpainBy, monitor.BlockedInSpainSeenAtUtc, now));
    }
}

public sealed class ListMonitorsHandler(IMonitorRepository monitors, MonitorPresenter presenter)
{
    public async Task<Result<MonitorListResponse>> HandleAsync(
        Guid teamId,
        Guid? projectId,
        string? status,
        CancellationToken ct)
    {
        MonitorStatus? statusFilter = null;
        if (!string.IsNullOrEmpty(status))
        {
            if (!MonitorEnums.TryParse<MonitorStatus>(status, out var parsed))
            {
                return Result<MonitorListResponse>.Failure(
                    AppError.Validation("status", "Status must be 'pending', 'up', 'degraded', 'down', or 'paused'."));
            }

            statusFilter = parsed;
        }

        var items = await monitors.ListAsync(teamId, projectId, statusFilter, ct);
        return Result<MonitorListResponse>.Success(await presenter.ToListAsync(teamId, items, ct));
    }
}

public sealed class GetMonitorHandler(IMonitorRepository monitors, MonitorPresenter presenter)
{
    public async Task<Result<MonitorDetail>> HandleAsync(Guid teamId, Guid monitorId, CancellationToken ct)
    {
        var monitor = await monitors.GetAsync(teamId, monitorId, ct);
        return monitor is null
            ? Result<MonitorDetail>.Failure(MonitorRules.NotFound(monitorId))
            : Result<MonitorDetail>.Success(await presenter.ToDetailAsync(monitor, ct));
    }
}

public sealed class CreateMonitorHandler(
    IMonitorRepository monitors,
    IProjectRepository projects,
    MonitorSecrets secrets,
    MonitorPresenter presenter,
    ILimitLock limitLock,
    TimeProvider clock)
{
    public async Task<Result<MonitorDetail>> HandleAsync(Guid teamId, CreateMonitorRequest request, CancellationToken ct)
    {
        var validator = new MonitorValidator();
        var now = clock.GetUtcNow();

        var monitor = new Monitor
        {
            TeamId = teamId,
            ProjectId = request.ProjectId,
            Name = validator.Name(request.Name),
            Url = validator.Url(request.Url),
            HttpMethod = validator.HttpMethod(request.HttpMethod),
            IntervalSeconds = validator.IntervalSeconds(request.IntervalSeconds ?? FreePlanLimits.DefaultIntervalSeconds),
            TimeoutMs = validator.TimeoutMs(request.TimeoutMs ?? 10000),
            Assertions = validator.Assertions(request.Assertions),
            NextRunAtUtc = now,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        var headers = validator.Headers(request.Headers);
        var body = validator.Body(request.Body);

        if (request.ProjectId is { } projectId && !await projects.ExistsAsync(teamId, projectId, ct))
        {
            validator.Fail("projectId", "The project does not exist in this team.");
        }

        if (validator.HasErrors)
        {
            return Result<MonitorDetail>.Failure(validator.ToError());
        }

        // Before the lock: encrypting may call Key Vault.
        secrets.SetHeaders(monitor, headers);
        secrets.SetBody(monitor, body);

        return await limitLock.RunAsync(teamId, async () =>
        {
            if (await monitors.CountAsync(teamId, ct) >= FreePlanLimits.MaxMonitorsPerTeam)
            {
                return Result<MonitorDetail>.Failure(MonitorRules.TeamFull());
            }

            monitors.Add(monitor);
            await monitors.SaveChangesAsync(ct);

            return Result<MonitorDetail>.Success(await presenter.ToDetailAsync(monitor, ct));
        }, ct);
    }
}

public sealed class UpdateMonitorHandler(
    IMonitorRepository monitors,
    IProjectRepository projects,
    MonitorSecrets secrets,
    MonitorPresenter presenter,
    TimeProvider clock)
{
    public async Task<Result<MonitorDetail>> HandleAsync(
        Guid teamId,
        Guid monitorId,
        UpdateMonitorRequest request,
        CancellationToken ct)
    {
        var monitor = await monitors.GetAsync(teamId, monitorId, ct);
        if (monitor is null)
        {
            return Result<MonitorDetail>.Failure(MonitorRules.NotFound(monitorId));
        }

        // Validate everything first; changes below are only saved when all of it is valid.
        var validator = new MonitorValidator();
        var name = request.Name.HasValue ? validator.Name(request.Name.Value) : null;
        var url = request.Url.HasValue ? validator.Url(request.Url.Value) : null;
        var method = request.HttpMethod.HasValue ? validator.HttpMethod(request.HttpMethod.Value) : null;
        var interval = request.IntervalSeconds.HasValue ? validator.IntervalSeconds(request.IntervalSeconds.Value) : (int?)null;
        var timeout = request.TimeoutMs.HasValue ? validator.TimeoutMs(request.TimeoutMs.Value) : (int?)null;
        var headers = request.Headers.HasValue ? validator.Headers(request.Headers.Value) : null;
        var body = request.Body.HasValue ? validator.Body(request.Body.Value) : null;
        var assertions = request.Assertions.HasValue ? validator.Assertions(request.Assertions.Value) : null;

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
            return Result<MonitorDetail>.Failure(validator.ToError());
        }

        var now = clock.GetUtcNow();
        monitor.Name = name ?? monitor.Name;
        monitor.HttpMethod = method ?? monitor.HttpMethod;
        monitor.TimeoutMs = timeout ?? monitor.TimeoutMs;
        monitor.UpdatedAtUtc = now;

        if (url is not null)
        {
            // Before the headers and body below: a new server drops the stored ones, not those in this request.
            monitor.ChangeUrl(url);
        }

        if (interval is not null)
        {
            monitor.ChangeInterval(interval.Value, now);
        }

        if (request.ProjectId.HasValue)
        {
            monitor.ProjectId = request.ProjectId.Value;
        }

        if (headers is not null)
        {
            secrets.SetHeaders(monitor, headers);
        }

        if (request.Body.HasValue)
        {
            secrets.SetBody(monitor, body);
        }

        if (assertions is not null)
        {
            monitor.Assertions.Clear();
            monitor.Assertions.AddRange(assertions);
        }

        if (request.IsPaused.Value is true && !monitor.IsPaused)
        {
            monitor.Pause();
        }
        else if (request.IsPaused.Value is false && monitor.IsPaused)
        {
            var lastCheck = await monitors.ListChecksAsync(teamId, monitorId, 1, ct);
            monitor.Resume(lastCheck.Count > 0 ? lastCheck[0].Status : MonitorStatus.Pending, now);
        }

        await monitors.SaveChangesAsync(ct);

        return Result<MonitorDetail>.Success(await presenter.ToDetailAsync(monitor, ct));
    }
}

public sealed class DeleteMonitorHandler(IMonitorRepository monitors)
{
    public async Task<Result> HandleAsync(Guid teamId, Guid monitorId, CancellationToken ct) =>
        await monitors.DeleteAsync(teamId, monitorId, ct)
            ? Result.Success()
            : Result.Failure(MonitorRules.NotFound(monitorId));
}
