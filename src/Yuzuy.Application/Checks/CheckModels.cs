using System.Net;

namespace Yuzuy.Application.Checks;

public sealed record CheckRequest(
    string Url,
    string HttpMethod,
    IReadOnlyDictionary<string, string> Headers,
    string? Body,
    int TimeoutMs)
{
    // Records print every property by default; headers and body are secrets.
    public override string ToString() => $"CheckRequest {{ HttpMethod = {HttpMethod}, TimeoutMs = {TimeoutMs} }}";
}

/// <summary>What happened on the wire. <see cref="Error"/> is set when no usable response was received.</summary>
public sealed record CheckOutcome
{
    public int? HttpStatusCode { get; init; }

    public int? DnsMs { get; init; }

    public int? TcpMs { get; init; }

    public int? TlsMs { get; init; }

    public int? TtfbMs { get; init; }

    public int TotalMs { get; init; }

    public DateTimeOffset? SslExpiresAtUtc { get; init; }

    public string? SslIssuer { get; init; }

    public IReadOnlyDictionary<string, string> ResponseHeaders { get; init; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    public string ResponseBody { get; init; } = string.Empty;

    /// <summary>Every address the request's hosts resolved to, redirects included. Internal: never shown to users.</summary>
    public IReadOnlyList<IPAddress> Addresses { get; init; } = [];

    /// <summary>User-facing failure text. Must never contain request headers, body, or resolved IPs.</summary>
    public string? Error { get; init; }

    /// <summary>True when the SSRF guard refused the target, so retrying is pointless.</summary>
    public bool IsBlocked { get; init; }

    public override string ToString() => $"CheckOutcome {{ HttpStatusCode = {HttpStatusCode}, Error = {Error} }}";
}

public sealed record CheckEvaluation(Domain.Monitors.MonitorStatus Status, string? ErrorSummary);

public sealed record CheckResultResponse(
    long CheckResultId,
    Guid MonitorId,
    DateTimeOffset ExecutedAt,
    string Status,
    int? HttpStatusCode,
    int? DnsMs,
    int? TcpMs,
    int? TlsMs,
    int? TtfbMs,
    int TotalMs,
    int? SslDaysRemaining,
    string? ErrorSummary);

public sealed record CheckListResponse(IReadOnlyList<CheckResultResponse> Checks);
