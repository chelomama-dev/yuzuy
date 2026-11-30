namespace Yuzuy.Domain.Users;

public sealed class Device
{
    public Guid InstallationId { get; init; }

    public Guid UserId { get; set; }

    public required string Platform { get; set; }

    public required string PushToken { get; set; }

    public DateTimeOffset LastSeenAtUtc { get; set; }
}
