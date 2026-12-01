namespace Yuzuy.Domain.Monitors;

public sealed class MonitorHourlyStat
{
    public Guid MonitorId { get; init; }

    public Guid TeamId { get; init; }

    public DateTimeOffset BucketStartUtc { get; init; }

    public int TotalChecks { get; set; }

    public int UpChecks { get; set; }

    public int DegradedChecks { get; set; }

    public int DownChecks { get; set; }

    public int AvgTotalMs { get; set; }

    public int P95TotalMs { get; set; }

    public int MaxTotalMs { get; set; }

    public double UptimePercent => TotalChecks == 0 ? 0.0 : Math.Round(100.0 * UpChecks / TotalChecks, 2);

    public static DateTimeOffset TruncateToHour(DateTimeOffset timestamp)
    {
        var utc = timestamp.ToUniversalTime();
        return new DateTimeOffset(utc.Year, utc.Month, utc.Day, utc.Hour, 0, 0, TimeSpan.Zero);
    }
}
