namespace Yuzuy.Domain.Teams;

public sealed class Team
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public required string Name { get; set; }

    public DateTimeOffset CreatedAtUtc { get; init; }

    /// <summary>Last <c>blocked_in_spain</c> alert. A block hits many monitors at once, so the team gets one for all.</summary>
    public DateTimeOffset? LastSpainBlockAlertAtUtc { get; init; }

    public List<TeamMember> Members { get; init; } = [];

    public List<TeamInvitation> Invitations { get; init; } = [];
}
