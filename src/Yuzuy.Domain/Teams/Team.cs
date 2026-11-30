namespace Yuzuy.Domain.Teams;

public sealed class Team
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public required string Name { get; set; }

    public DateTimeOffset CreatedAtUtc { get; init; }

    public List<TeamMember> Members { get; init; } = [];

    public List<TeamInvitation> Invitations { get; init; } = [];
}
