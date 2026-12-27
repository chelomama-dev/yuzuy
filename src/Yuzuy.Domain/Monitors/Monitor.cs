namespace Yuzuy.Domain.Monitors;

public sealed class Monitor
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public Guid TeamId { get; init; }

    public Guid? ProjectId { get; set; }

    public required string Name { get; set; }

    public required string Url { get; set; }

    public required string HttpMethod { get; set; }

    /// <summary>Encrypted JSON object of header names and values; never leaves the backend.</summary>
    public string? EncryptedHeaders { get; set; }

    /// <summary>JSON array with the header names only, safe to return to clients.</summary>
    public string HeaderNamesJson { get; set; } = "[]";

    /// <summary>Encrypted request body; never leaves the backend.</summary>
    public string? EncryptedBody { get; set; }

    public bool HasBody { get; set; }

    public int IntervalSeconds { get; set; }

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
    }

    private static bool HasSameOrigin(string left, string right) =>
        Uri.Compare(new Uri(left), new Uri(right), UriComponents.SchemeAndServer, UriFormat.UriEscaped, StringComparison.OrdinalIgnoreCase) == 0;

    public static int? DaysUntil(DateTimeOffset? expiresAtUtc, DateTimeOffset nowUtc) =>
        expiresAtUtc is { } expiry ? (int)Math.Floor((expiry - nowUtc).TotalDays) : null;
}
