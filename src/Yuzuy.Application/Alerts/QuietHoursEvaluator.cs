using System.Globalization;

namespace Yuzuy.Application.Alerts;

/// <summary>
/// Evaluates whether a UTC instant falls inside a user's configured <c>[quietHoursStart, quietHoursEnd)</c> local
/// wall-clock window in their IANA time zone. Supports both same-day and overnight ranges (e.g. 23:00–07:30).
/// </summary>
public static class QuietHoursEvaluator
{
    public static bool IsInQuietHours(
        DateTimeOffset utcNow,
        string? timeZoneId,
        string? quietHoursStart,
        string? quietHoursEnd)
    {
        if (string.IsNullOrWhiteSpace(quietHoursStart) || string.IsNullOrWhiteSpace(quietHoursEnd))
        {
            return false;
        }

        if (!TimeOnly.TryParseExact(quietHoursStart, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start)
            || !TimeOnly.TryParseExact(quietHoursEnd, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var end))
        {
            return false;
        }

        if (start == end)
        {
            return false;
        }

        var timeZone = ResolveTimeZone(timeZoneId);
        var localTime = TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(utcNow, timeZone).DateTime);

        return start < end
            ? localTime >= start && localTime < end
            : localTime >= start || localTime < end;
    }

    private static TimeZoneInfo ResolveTimeZone(string? timeZoneId)
    {
        if (!string.IsNullOrWhiteSpace(timeZoneId)
            && TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out var resolved))
        {
            return resolved;
        }

        return TimeZoneInfo.Utc;
    }
}
