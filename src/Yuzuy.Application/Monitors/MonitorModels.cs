using Yuzuy.Application.Common;
using Yuzuy.Domain.Monitors;

namespace Yuzuy.Application.Monitors;

public sealed record AssertionRequest(
    string? Type,
    string? Target,
    string? Operator,
    string? ExpectedValue,
    string? Severity);

// Plain classes on purpose: a record's generated ToString would print the secret headers and body.
public sealed class CreateMonitorRequest
{
    public Guid? ProjectId { get; init; }

    public string? Name { get; init; }

    public string? Url { get; init; }

    public string? HttpMethod { get; init; }

    public Dictionary<string, string?>? Headers { get; init; }

    public string? Body { get; init; }

    public int? IntervalSeconds { get; init; }

    public int? TimeoutMs { get; init; }

    public List<AssertionRequest>? Assertions { get; init; }
}

public sealed class UpdateMonitorRequest
{
    public Optional<Guid?> ProjectId { get; init; }

    public Optional<string> Name { get; init; }

    public Optional<string> Url { get; init; }

    public Optional<string> HttpMethod { get; init; }

    public Optional<Dictionary<string, string?>> Headers { get; init; }

    public Optional<string> Body { get; init; }

    public Optional<int?> IntervalSeconds { get; init; }

    public Optional<int?> TimeoutMs { get; init; }

    public Optional<bool?> IsPaused { get; init; }

    public Optional<List<AssertionRequest>> Assertions { get; init; }
}

public sealed record AssertionResponse(
    Guid AssertionId,
    string Type,
    string? Target,
    string Operator,
    string? ExpectedValue,
    string Severity);

/// <param name="BlockedInSpainBy">Spanish operators blocking its address: empty when none does, null when unknown.</param>
public sealed record MonitorSummary(
    Guid MonitorId,
    Guid? ProjectId,
    string Name,
    string Url,
    string HttpMethod,
    int IntervalSeconds,
    int TimeoutMs,
    string Status,
    bool IsPaused,
    DateTimeOffset? LastCheckedAt,
    int? LastTotalMs,
    double? Uptime24hPercent,
    int? SslDaysRemaining,
    DateTimeOffset CreatedAt,
    IReadOnlyList<string>? BlockedInSpainBy);

public sealed record MonitorListResponse(IReadOnlyList<MonitorSummary> Monitors);

public sealed record MonitorDetail(
    Guid MonitorId,
    Guid? ProjectId,
    string Name,
    string Url,
    string HttpMethod,
    IReadOnlyList<string> HeaderNames,
    bool HasBody,
    int IntervalSeconds,
    int TimeoutMs,
    string Status,
    bool IsPaused,
    DateTimeOffset? LastCheckedAt,
    int? LastTotalMs,
    double? Uptime24hPercent,
    int? SslDaysRemaining,
    string? SslIssuer,
    DateTimeOffset? SslExpiresAt,
    IReadOnlyList<AssertionResponse> Assertions,
    DateTimeOffset CreatedAt,
    IReadOnlyList<string>? BlockedInSpainBy);

/// <summary>Everything the list needs from a monitor; leaves the encrypted columns in the database.</summary>
public sealed record MonitorListItem(
    Guid Id,
    Guid? ProjectId,
    string Name,
    string Url,
    string HttpMethod,
    int IntervalSeconds,
    int TimeoutMs,
    MonitorStatus Status,
    bool IsPaused,
    DateTimeOffset? LastCheckedAtUtc,
    int? LastTotalMs,
    DateTimeOffset? SslExpiresAtUtc,
    string? BlockedInSpainBy,
    DateTimeOffset? BlockedInSpainSeenAtUtc,
    DateTimeOffset CreatedAtUtc);
