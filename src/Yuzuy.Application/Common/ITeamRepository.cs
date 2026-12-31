using Yuzuy.Application.Me;
using Yuzuy.Domain.Teams;

namespace Yuzuy.Application.Common;

public interface ITeamRepository
{
    Task<IReadOnlyList<UserTeamSummary>> GetTeamsForUserAsync(Guid userId, CancellationToken ct);

    Task<IReadOnlyList<UserInvitationSummary>> GetOpenInvitationsForEmailAsync(
        string normalizedEmail,
        Guid excludeUserId,
        DateTimeOffset nowUtc,
        CancellationToken ct);

    Task<int> CountTeamsForUserAsync(Guid userId, CancellationToken ct);

    Task<bool> IsMemberAsync(Guid teamId, Guid userId, CancellationToken ct);

    Task<bool> IsAdminAsync(Guid teamId, Guid userId, CancellationToken ct);

    Task<Team?> GetWithMembersAsync(Guid teamId, CancellationToken ct);

    Task<IReadOnlyList<Team>> GetTeamsWithMembersForUserAsync(Guid userId, CancellationToken ct);

    Task<Team?> GetWithMembersAndInvitationsAsync(Guid teamId, CancellationToken ct);

    Task<TeamInvitation?> GetInvitationByIdAsync(Guid invitationId, CancellationToken ct);

    Task<IReadOnlyList<TeamInvitation>> GetOpenInvitationsForTeamAsync(
        Guid teamId,
        DateTimeOffset nowUtc,
        CancellationToken ct);

    Task<IReadOnlyList<TeamInvitation>> GetInvitationsSentByUserAsync(Guid userId, CancellationToken ct);

    /// <summary>Deletes them right away, not on save: one accepted or cancelled meanwhile is not an error.</summary>
    Task DeleteInvitationsSentByAsync(Guid teamId, Guid userId, CancellationToken ct);

    Task UnassignProjectMonitorsForTeamAsync(Guid teamId, CancellationToken ct);

    Task AddTeamAsync(Team team, CancellationToken ct);

    void RemoveTeam(Team team);

    Task AddInvitationAsync(TeamInvitation invitation, CancellationToken ct);

    void RemoveInvitation(TeamInvitation invitation);

    Task SaveChangesAsync(CancellationToken ct);
}
