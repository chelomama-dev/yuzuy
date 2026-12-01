namespace Yuzuy.Application.Stats;

public sealed record MonitorHourlyStatBucketResponse(
    DateTimeOffset BucketStart,
    int TotalChecks,
    int UpChecks,
    int DegradedChecks,
    int DownChecks,
    double UptimePercent,
    int AvgTotalMs,
    int P95TotalMs,
    int MaxTotalMs);

public sealed record MonitorStatsResponse(
    Guid MonitorId,
    int Hours,
    IReadOnlyList<MonitorHourlyStatBucketResponse> Buckets);
