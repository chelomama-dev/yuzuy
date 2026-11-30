using Yuzuy.Domain.Users;

namespace Yuzuy.Domain.Teams;

public sealed class TeamInvitation
{
    public static readonly TimeSpan DefaultLifetime = TimeSpan.FromDays(7);

    public Guid Id { get; init; } = Guid.NewGuid();

    public Guid TeamId { get; init; }

    public required string Email { get; init; }

    public Guid InvitedByUserId { get; init; }

    public DateTimeOffset CreatedAtUtc { get; init; }

    public DateTimeOffset ExpiresAtUtc { get; init; }

    public Team? Team { get; init; }

    public User? InvitedByUser { get; init; }
}
