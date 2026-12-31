namespace Yuzuy.Domain.Users;

public sealed class User
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public required string EntraOid { get; init; }

    public string? Email { get; set; }

    public string? DisplayName { get; set; }

    /// <summary>IANA time zone for quiet hours and email times; null until chosen, then UTC is used.</summary>
    public string? TimeZone { get; set; }

    /// <summary>UI, push and email language (<see cref="UserLanguages"/>); null until chosen.</summary>
    public string? Language { get; set; }

    public string? QuietHoursStart { get; set; }

    public string? QuietHoursEnd { get; set; }

    /// <summary>Whether alerts are also emailed to this user. On by default.</summary>
    public bool EmailAlertsEnabled { get; set; } = true;

    /// <summary>The UTC day <see cref="ManualChecksUsed"/> counts; null until the first on-demand check.</summary>
    public DateOnly? ManualChecksDayUtc { get; set; }

    /// <summary>On-demand checks used on <see cref="ManualChecksDayUtc"/>.</summary>
    public int ManualChecksUsed { get; set; }

    /// <summary>The UTC day <see cref="ChannelTestsUsed"/> counts; null until the first test of an alert channel.</summary>
    public DateOnly? ChannelTestsDayUtc { get; set; }

    public int ChannelTestsUsed { get; set; }

    public DateTimeOffset CreatedAtUtc { get; init; }

    public DateTimeOffset UpdatedAtUtc { get; set; }

    public static string? NormalizeEmail(string? email) =>
        string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();
}
