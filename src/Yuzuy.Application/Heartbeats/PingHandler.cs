using Microsoft.Extensions.Logging;
using Yuzuy.Application.Alerts;
using Yuzuy.Application.Checks;
using Yuzuy.Application.Common;
using Yuzuy.Domain.Monitors;

namespace Yuzuy.Application.Heartbeats;

/// <summary>
/// Takes a ping. Anyone with the token can send as many as they like, and each recorded one is a row and maybe an
/// alert to the whole team, so repeated pings only move the deadline and new failures have an hourly cap.
/// </summary>
public sealed class PingHandler(
    IHeartbeatRepository heartbeats,
    ICheckStore store,
    IAlertDispatcher alerts,
    TimeProvider clock,
    ILogger<PingHandler> logger)
{
    /// <summary>Just under the shortest period, so a job that pings on schedule gets every ping in the history.</summary>
    public static readonly TimeSpan MinRecordGap = TimeSpan.FromMinutes(4);

    /// <summary>Above the 15 that <see cref="MinRecordGap"/> allows, so only a job that keeps flapping reaches it.</summary>
    public const int MaxRecordsPerHour = 24;

    public async Task<Result> HandleAsync(string token, bool failed, CancellationToken ct)
    {
        var target = await heartbeats.FindByTokenHashAsync(PingToken.Hash(token), ct);
        if (target is null)
        {
            return Result.Failure(AppError.NotFound("Unknown heartbeat."));
        }

        var now = clock.GetUtcNow();
        var status = failed ? MonitorStatus.Down : MonitorStatus.Up;
        var nextDeadline = Monitor.PingDeadline(now, target.PeriodSeconds, target.GraceSeconds);
        var recent = await heartbeats.ListResultTimesAsync(target.TeamId, target.MonitorId, now.AddHours(-1), ct);

        var isCapped = recent.Count >= MaxRecordsPerHour;
        var isRepeated = target.Status == status && (isCapped || recent.Any(at => at > now - MinRecordGap));
        if ((target.IsPaused || isRepeated)
            && await heartbeats.TryExtendAsync(target.TeamId, target.MonitorId, status, now, nextDeadline, ct))
        {
            return Result.Success();
        }

        // Only new failures are refused. A recovery is always taken, or a healthy job would stay down; there can't be
        // more of them than failures.
        if (isCapped && failed)
        {
            return Result.Failure(AppError.TooManyRequests(UserMessages.TooManyRequests));
        }

        var summary = failed ? "The job reported a failure." : null;
        var result = new CheckResult
        {
            TeamId = target.TeamId,
            MonitorId = target.MonitorId,
            ExecutedAtUtc = now,
            Status = status,
            ErrorSummary = summary
        };

        // From here on, a job that hangs up must not lose its alert.
        var recorded = await store.TryRecordAsync(
            result, new CheckOutcome(), summary, nextDeadline, HeartbeatSignal.Ping, spainBlock: null, CancellationToken.None);
        await alerts.DispatchAllAsync(recorded.Alerts, logger, CancellationToken.None);
        return Result.Success();
    }
}
