namespace Yuzuy.Domain.Monitors;

/// <summary>
/// Evaluates SSL certificate expiry alert thresholds (14 / 7 / 1 days remaining) without re-alerting on every check
/// for the same certificate and threshold.
/// </summary>
public static class SslExpiryPolicy
{
    public static int? GetThreshold(int? sslDaysRemaining) => sslDaysRemaining switch
    {
        null => null,
        <= 1 => 1,
        <= 7 => 7,
        <= 14 => 14,
        _ => null
    };

    /// <summary>
    /// Returns the newly crossed threshold (14, 7, or 1) when an <c>ssl_expiring</c> alert should be dispatched,
    /// or <see langword="null"/> when no new threshold was crossed.
    /// </summary>
    public static int? EvaluateAlertThreshold(
        DateTimeOffset? currentExpiresAtUtc,
        int? sslDaysRemaining,
        DateTimeOffset? lastAlertExpiresAtUtc,
        int? lastAlertThresholdDays)
    {
        if (currentExpiresAtUtc is null)
        {
            return null;
        }

        var threshold = GetThreshold(sslDaysRemaining);
        if (threshold is null)
        {
            return null;
        }

        var sameCertificate = lastAlertExpiresAtUtc is { } previous && previous == currentExpiresAtUtc.Value;
        if (!sameCertificate || lastAlertThresholdDays is null || threshold.Value < lastAlertThresholdDays.Value)
        {
            return threshold.Value;
        }

        return null;
    }
}
