using Yuzuy.Domain.Users;

namespace Yuzuy.Domain.Teams;

public sealed class TeamMember
{
    public Guid TeamId { get; init; }

    public Guid UserId { get; init; }

    public TeamRole Role { get; set; }

    public DateTimeOffset JoinedAtUtc { get; init; }

    public Team? Team { get; init; }

    public User? User { get; init; }
}
