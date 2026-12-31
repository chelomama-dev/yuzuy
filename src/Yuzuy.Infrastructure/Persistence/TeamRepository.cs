using Microsoft.EntityFrameworkCore;
using Yuzuy.Application.Common;
using Yuzuy.Application.Me;
using Yuzuy.Domain.Teams;

namespace Yuzuy.Infrastructure.Persistence;

public sealed class TeamRepository(YuzuyDbContext db) : ITeamRepository
{
    public async Task<IReadOnlyList<UserTeamSummary>> GetTeamsForUserAsync(Guid userId, CancellationToken ct)
    {
        var rows = await db.TeamMembers
            .AsNoTracking()
            .Where(m => m.UserId == userId)
            .Select(m => new
            {
                m.TeamId,
                Name = m.Team!.Name,
                m.Role,
                MemberCount = m.Team!.Members.Count
            })
            .OrderBy(x => x.Name)
            .ToListAsync(ct);

        return rows
            .Select(x => new UserTeamSummary(
                x.TeamId,
                x.Name,
                x.Role == TeamRole.Admin ? "admin" : "member",
                x.MemberCount))
            .ToList();
    }

    public async Task<IReadOnlyList<UserInvitationSummary>> GetOpenInvitationsForEmailAsync(
        string normalizedEmail,
        Guid excludeUserId,
        DateTimeOffset nowUtc,
        CancellationToken ct)
    {
        var memberTeamIds = db.TeamMembers
            .Where(m => m.UserId == excludeUserId)
            .Select(m => m.TeamId);

        var rows = await db.TeamInvitations
            .AsNoTracking()
            .Where(i => i.Email == normalizedEmail && i.ExpiresAtUtc > nowUtc && !memberTeamIds.Contains(i.TeamId))
            .OrderByDescending(i => i.CreatedAtUtc)
            .Select(i => new UserInvitationSummary(
                i.Id,
                new InvitationTeamRef(i.TeamId, i.Team!.Name),
                i.InvitedByUser != null ? i.InvitedByUser.DisplayName : null,
                i.ExpiresAtUtc))
            .ToListAsync(ct);

        return rows;
    }

    public Task<int> CountTeamsForUserAsync(Guid userId, CancellationToken ct) =>
        db.TeamMembers.CountAsync(m => m.UserId == userId, ct);

    public Task<bool> IsMemberAsync(Guid teamId, Guid userId, CancellationToken ct) =>
        db.TeamMembers.AnyAsync(m => m.TeamId == teamId && m.UserId == userId, ct);

    public Task<bool> IsAdminAsync(Guid teamId, Guid userId, CancellationToken ct) =>
        db.TeamMembers.AnyAsync(m => m.TeamId == teamId && m.UserId == userId && m.Role == TeamRole.Admin, ct);

    public Task<Team?> GetWithMembersAsync(Guid teamId, CancellationToken ct) =>
        db.Teams
            .Include(t => t.Members)
            .ThenInclude(m => m.User)
            .FirstOrDefaultAsync(t => t.Id == teamId, ct);

    public async Task<IReadOnlyList<Team>> GetTeamsWithMembersForUserAsync(Guid userId, CancellationToken ct)
    {
        var teamIds = db.TeamMembers
            .Where(m => m.UserId == userId)
            .Select(m => m.TeamId);

        return await db.Teams
            .Include(t => t.Members)
            .Where(t => teamIds.Contains(t.Id))
            .ToListAsync(ct);
    }

    public Task<Team?> GetWithMembersAndInvitationsAsync(Guid teamId, CancellationToken ct) =>
        db.Teams
            .Include(t => t.Members)
            .ThenInclude(m => m.User)
            .Include(t => t.Invitations)
            .ThenInclude(i => i.InvitedByUser)
            .FirstOrDefaultAsync(t => t.Id == teamId, ct);

    public Task<TeamInvitation?> GetInvitationByIdAsync(Guid invitationId, CancellationToken ct) =>
        db.TeamInvitations.FirstOrDefaultAsync(i => i.Id == invitationId, ct);

    public async Task<IReadOnlyList<TeamInvitation>> GetOpenInvitationsForTeamAsync(
        Guid teamId,
        DateTimeOffset nowUtc,
        CancellationToken ct)
    {
        return await db.TeamInvitations
            .AsNoTracking()
            .Include(i => i.InvitedByUser)
            .Where(i => i.TeamId == teamId && i.ExpiresAtUtc > nowUtc)
            .OrderByDescending(i => i.CreatedAtUtc)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<TeamInvitation>> GetInvitationsSentByUserAsync(Guid userId, CancellationToken ct) =>
        await db.TeamInvitations
            .Where(i => i.InvitedByUserId == userId)
            .ToListAsync(ct);

    public Task DeleteInvitationsSentByAsync(Guid teamId, Guid userId, CancellationToken ct) =>
        db.TeamInvitations
            .Where(i => i.TeamId == teamId && i.InvitedByUserId == userId)
            .ExecuteDeleteAsync(ct);

    public Task UnassignProjectMonitorsForTeamAsync(Guid teamId, CancellationToken ct) =>
        db.Monitors
            .Where(m => m.TeamId == teamId && m.ProjectId != null)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.ProjectId, (Guid?)null), ct);

    public async Task AddTeamAsync(Team team, CancellationToken ct) =>
        await db.Teams.AddAsync(team, ct);

    public void RemoveTeam(Team team) => db.Teams.Remove(team);

    public async Task AddInvitationAsync(TeamInvitation invitation, CancellationToken ct) =>
        await db.TeamInvitations.AddAsync(invitation, ct);

    public void RemoveInvitation(TeamInvitation invitation) => db.TeamInvitations.Remove(invitation);

    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
