namespace Yuzuy.Domain.Monitors;

public sealed class CheckResult
{
    public long Id { get; init; }

    public Guid TeamId { get; init; }

    public Guid MonitorId { get; init; }

    public DateTimeOffset ExecutedAtUtc { get; init; }

    public MonitorStatus Status { get; init; }

    public int? HttpStatusCode { get; init; }

    public int? DnsMs { get; init; }

    public int? TcpMs { get; init; }

    public int? TlsMs { get; init; }

    public int? TtfbMs { get; init; }

    public int TotalMs { get; init; }

    public int? SslDaysRemaining { get; init; }

    public string? ErrorSummary { get; init; }
}
