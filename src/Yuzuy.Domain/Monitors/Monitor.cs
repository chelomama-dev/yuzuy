namespace Yuzuy.Domain.Monitors;

public sealed class Monitor
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public Guid TeamId { get; init; }

    public Guid? ProjectId { get; set; }

    public MonitorKind Kind { get; init; } = MonitorKind.Http;

    public required string Name { get; set; }

    /// <summary>Empty for a heartbeat, like <see cref="HttpMethod"/>.</summary>
    public required string Url { get; set; }

    public required string HttpMethod { get; set; }

    /// <summary>Encrypted JSON object of header names and values; never leaves the backend.</summary>
    public string? EncryptedHeaders { get; set; }

    /// <summary>JSON array with the header names only, safe to return to clients.</summary>
    public string HeaderNamesJson { get; set; } = "[]";

    /// <summary>Encrypted request body; never leaves the backend.</summary>
    public string? EncryptedBody { get; set; }

    public bool HasBody { get; set; }

    /// <summary>Time between checks or, for a heartbeat, between expected pings.</summary>
    public int IntervalSeconds { get; set; }

    /// <summary>Heartbeats only: how late a ping can be before the monitor goes down.</summary>
    public int GraceSeconds { get; set; }

    /// <summary>Heartbeats only: SHA-256 of the ping token, to find the monitor by it.</summary>
    public byte[]? PingTokenHash { get; set; }

    /// <summary>Heartbeats only: the ping token encrypted, to show its URL again.</summary>
    public string? EncryptedPingToken { get; set; }

    /// <summary>Heartbeats only: last signal from the job, a failure included.</summary>
    public DateTimeOffset? LastPingAtUtc { get; init; }

    public int TimeoutMs { get; set; }

    public MonitorStatus Status { get; private set; } = MonitorStatus.Pending;

    public bool IsPaused { get; private set; }

    public DateTimeOffset? LastCheckedAtUtc { get; init; }

    public int? LastTotalMs { get; init; }

    public DateTimeOffset? SslExpiresAtUtc { get; private set; }

    public string? SslIssuer { get; private set; }

    /// <summary>Last SSL expiry threshold (14, 7, or 1 days) for which an alert was dispatched.</summary>
    public int? LastSslAlertThresholdDays { get; private set; }

    /// <summary>Certificate expiry timestamp associated with <see cref="LastSslAlertThresholdDays"/>.</summary>
    public DateTimeOffset? LastSslAlertExpiresAtUtc { get; private set; }

    /// <summary>
    /// Spanish operators blocking one of its addresses at <see cref="BlockedInSpainSeenAtUtc"/>, separated by commas.
    /// Empty when none does, null when unknown.
    /// </summary>
    public string? BlockedInSpainBy { get; private set; }

    public DateTimeOffset? BlockedInSpainSeenAtUtc { get; private set; }

    /// <summary>
    /// Heartbeats only: what the last ping or missed deadline said, also while paused. Null before the first ping.
    /// </summary>
    public MonitorStatus? LastSignalStatus { get; init; }

    /// <summary>When the worker looks at it next. For a heartbeat, the deadline of the next ping.</summary>
    public DateTimeOffset NextRunAtUtc { get; set; }

    /// <summary>Lease held by the worker replica that is running this monitor.</summary>
    public DateTimeOffset? LockedUntilUtc { get; init; }

    public DateTimeOffset CreatedAtUtc { get; init; }

    public DateTimeOffset UpdatedAtUtc { get; set; }

    public List<MonitorAssertion> Assertions { get; init; } = [];

    public void Pause()
    {
        IsPaused = true;
        Status = MonitorStatus.Paused;
    }

    /// <summary>Resumes with the last known status and makes the monitor due immediately.</summary>
    public void Resume(MonitorStatus lastKnownStatus, DateTimeOffset nowUtc)
    {
        IsPaused = false;
        Status = lastKnownStatus;
        NextRunAtUtc = nowUtc;
    }

    /// <summary>Changes the interval, bringing the next run forward if it would now be too far away.</summary>
    public void ChangeInterval(int intervalSeconds, DateTimeOffset nowUtc)
    {
        IntervalSeconds = intervalSeconds;
        var latestNextRun = nowUtc.AddSeconds(intervalSeconds);
        if (NextRunAtUtc > latestNextRun)
        {
            NextRunAtUtc = latestNextRun;
        }
    }

    /// <summary>Deadline of a heartbeat that has no pings yet: the job may not be set up, so it can't be late.</summary>
    public static readonly DateTimeOffset NoDeadline = new(9999, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Deadline of the ping that follows one received at <paramref name="fromUtc"/>.</summary>
    public static DateTimeOffset PingDeadline(DateTimeOffset fromUtc, int periodSeconds, int graceSeconds) =>
        fromUtc.AddSeconds((double)periodSeconds + graceSeconds);

    /// <summary>Changes the schedule of a heartbeat, giving its job a whole new period to send the next ping.</summary>
    public void ChangePingSchedule(int periodSeconds, int graceSeconds, DateTimeOffset nowUtc)
    {
        if (IntervalSeconds == periodSeconds && GraceSeconds == graceSeconds)
        {
            return;
        }

        IntervalSeconds = periodSeconds;
        GraceSeconds = graceSeconds;
        RestartPingDeadline(nowUtc);
    }

    /// <summary>Resumes a heartbeat as its last signal left it, with a whole period to send the next ping.</summary>
    public void ResumeHeartbeat(DateTimeOffset nowUtc)
    {
        IsPaused = false;
        Status = LastSignalStatus ?? MonitorStatus.Pending;
        RestartPingDeadline(nowUtc);
    }

    private void RestartPingDeadline(DateTimeOffset nowUtc) =>
        NextRunAtUtc = LastPingAtUtc is null ? NoDeadline : PingDeadline(nowUtc, IntervalSeconds, GraceSeconds);

    /// <summary>
    /// Changes the URL, dropping certificate data that belonged to the previous one. Headers and body are kept only
    /// on the same scheme, host and port: they were written for that server.
    /// </summary>
    public void ChangeUrl(string url)
    {
        if (string.Equals(Url, url, StringComparison.Ordinal))
        {
            return;
        }

        if (!HasSameOrigin(Url, url))
        {
            EncryptedHeaders = null;
            HeaderNamesJson = "[]";
            EncryptedBody = null;
            HasBody = false;
        }

        Url = url;
        SslExpiresAtUtc = null;
        SslIssuer = null;
        LastSslAlertThresholdDays = null;
        LastSslAlertExpiresAtUtc = null;
        BlockedInSpainBy = null;
        BlockedInSpainSeenAtUtc = null;
    }

    private static bool HasSameOrigin(string left, string right) =>
        Uri.Compare(new Uri(left), new Uri(right), UriComponents.SchemeAndServer, UriFormat.UriEscaped, StringComparison.OrdinalIgnoreCase) == 0;

    /// <summary>Blocks come and go in hours, so an older answer (long interval, paused monitor) says nothing.</summary>
    public static readonly TimeSpan BlockedInSpainMaxAge = TimeSpan.FromHours(2);

    /// <summary>The operators blocking it now; null when unknown.</summary>
    public static IReadOnlyList<string>? CurrentBlockedInSpainBy(
        string? blockedBy, DateTimeOffset? seenAtUtc, DateTimeOffset nowUtc) =>
        blockedBy is null || seenAtUtc is not { } seenAt || nowUtc - seenAt > BlockedInSpainMaxAge
            ? null
            : blockedBy.Split(',', StringSplitOptions.RemoveEmptyEntries);

    public static int? DaysUntil(DateTimeOffset? expiresAtUtc, DateTimeOffset nowUtc) =>
        expiresAtUtc is { } expiry ? (int)Math.Floor((expiry - nowUtc).TotalDays) : null;
}
