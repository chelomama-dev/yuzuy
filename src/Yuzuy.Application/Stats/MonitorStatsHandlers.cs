using Yuzuy.Application.Common;
using Yuzuy.Application.Monitors;
using Yuzuy.Domain.Monitors;

namespace Yuzuy.Application.Stats;

public sealed class GetMonitorStatsHandler(
    IMonitorRepository monitors,
    IMonitorStatsRepository stats,
    TimeProvider clock)
{
    public const int DefaultHours = 24;
    public const int MinHours = 1;
    public const int MaxHours = 720;

    public async Task<Result<MonitorStatsResponse>> HandleAsync(
        Guid teamId,
        Guid monitorId,
        int? hours,
        CancellationToken ct)
    {
        if (!await monitors.ExistsAsync(teamId, monitorId, ct))
        {
            return Result<MonitorStatsResponse>.Failure(MonitorRules.NotFound(monitorId));
        }

        if (hours is < MinHours or > MaxHours)
        {
            return Result<MonitorStatsResponse>.Failure(
                AppError.Validation("hours", $"Hours must be between {MinHours} and {MaxHours}."));
        }

        var windowHours = hours ?? DefaultHours;
        var currentBucketStart = MonitorHourlyStat.TruncateToHour(clock.GetUtcNow());
        var sinceBucketStart = currentBucketStart.AddHours(-(windowHours - 1));

        var rows = await stats.ListAsync(teamId, monitorId, sinceBucketStart, ct);
        var buckets = rows
            .Select(r => new MonitorHourlyStatBucketResponse(
                r.BucketStartUtc,
                r.TotalChecks,
                r.UpChecks,
                r.DegradedChecks,
                r.DownChecks,
                r.UptimePercent,
                r.AvgTotalMs,
                r.P95TotalMs,
                r.MaxTotalMs))
            .ToList();

        return Result<MonitorStatsResponse>.Success(new MonitorStatsResponse(monitorId, windowHours, buckets));
    }
}
