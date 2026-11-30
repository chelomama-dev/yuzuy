namespace Yuzuy.Domain.Users;

public sealed class User
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public required string EntraOid { get; init; }

    public string? Email { get; set; }

    public string? DisplayName { get; set; }

    public string TimeZone { get; set; } = "UTC";

    public string? QuietHoursStart { get; set; }

    public string? QuietHoursEnd { get; set; }

    public DateTimeOffset CreatedAtUtc { get; init; }

    public DateTimeOffset UpdatedAtUtc { get; set; }

    public static string? NormalizeEmail(string? email) =>
        string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();
}
