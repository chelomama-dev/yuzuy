using System.Net.Mail;
using Yuzuy.Application.Common;
using Yuzuy.Application.Me;
using Yuzuy.Application.Monitors;
using Yuzuy.Domain.Teams;
using Yuzuy.Domain.Users;

namespace Yuzuy.Application.Teams;

public sealed class ListInvitationsHandler(
    UserSyncService userSync,
    ITeamRepository teams,
    TimeProvider clock)
{
    public async Task<Result<TeamInvitationsResponse>> HandleAsync(
        CallerIdentity caller,
        Guid teamId,
        CancellationToken ct)
    {
        var user = await userSync.EnsureUserAsync(caller, ct);
        var team = await teams.GetWithMembersAsync(teamId, ct);

        var membership = team?.Members.FirstOrDefault(m => m.UserId == user.Id);
        if (team is null || membership is null)
        {
            return Result<TeamInvitationsResponse>.Failure(AppError.NotFound($"Team {teamId} was not found."));
        }

        if (membership.Role != TeamRole.Admin)
        {
            return Result<TeamInvitationsResponse>.Failure(AppError.Forbidden());
        }

        var invitations = await teams.GetOpenInvitationsForTeamAsync(teamId, clock.GetUtcNow(), ct);
        var dtos = invitations
            .Select(i => new TeamInvitationDto(
                i.Id,
                i.Email,
                i.InvitedByUser?.DisplayName,
                i.CreatedAtUtc,
                i.ExpiresAtUtc))
            .ToList();

        return Result<TeamInvitationsResponse>.Success(new TeamInvitationsResponse(dtos));
    }
}

public sealed class CreateInvitationHandler(
    UserSyncService userSync,
    ITeamRepository teams,
    ILimitLock limitLock,
    TimeProvider clock)
{
    public async Task<Result<TeamInvitationDto>> HandleAsync(
        CallerIdentity caller,
        Guid teamId,
        string? email,
        CancellationToken ct)
    {
        var user = await userSync.EnsureUserAsync(caller, ct);
        return await limitLock.RunAsync(teamId, async () =>
        {
            var team = await teams.GetWithMembersAndInvitationsAsync(teamId, ct);

            var membership = team?.Members.FirstOrDefault(m => m.UserId == user.Id);
            if (team is null || membership is null)
            {
                return Result<TeamInvitationDto>.Failure(AppError.NotFound($"Team {teamId} was not found."));
            }

            if (membership.Role != TeamRole.Admin)
            {
                return Result<TeamInvitationDto>.Failure(AppError.Forbidden());
            }

            var normalizedEmail = User.NormalizeEmail(email);
            if (normalizedEmail is null || normalizedEmail.Length > 256 || !IsValidEmail(normalizedEmail))
            {
                return Result<TeamInvitationDto>.Failure(
                    AppError.Validation("email", "A valid email address is required."));
            }

            if (team.Members.Any(m => string.Equals(m.User?.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase)))
            {
                return Result<TeamInvitationDto>.Failure(
                    AppError.Conflict(UserMessages.AlreadyTeamMember));
            }

            var now = clock.GetUtcNow();
            var existing = team.Invitations.FirstOrDefault(i =>
                string.Equals(i.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase));

            if (existing is not null)
            {
                if (existing.ExpiresAtUtc > now)
                {
                    return Result<TeamInvitationDto>.Failure(
                        AppError.Conflict(UserMessages.InvitationAlreadyPending));
                }

                // Replace expired invitation for the same (TeamId, Email)
                teams.RemoveInvitation(existing);
                await teams.SaveChangesAsync(ct);
            }

            var openInvitations = team.Invitations.Count(i => i.ExpiresAtUtc > now);
            if (team.Members.Count + openInvitations >= FreePlanLimits.MaxMembersPerTeam)
            {
                return Result<TeamInvitationDto>.Failure(
                    AppError.Conflict(UserMessages.TeamMemberLimit(FreePlanLimits.MaxMembersPerTeam)));
            }

            var invitation = new TeamInvitation
            {
                TeamId = team.Id,
                Email = normalizedEmail,
                InvitedByUserId = user.Id,
                CreatedAtUtc = now,
                ExpiresAtUtc = now.Add(TeamInvitation.DefaultLifetime)
            };

            await teams.AddInvitationAsync(invitation, ct);
            await teams.SaveChangesAsync(ct);

            return Result<TeamInvitationDto>.Success(new TeamInvitationDto(
                invitation.Id,
                invitation.Email,
                user.DisplayName,
                invitation.CreatedAtUtc,
                invitation.ExpiresAtUtc));
        }, ct);
    }

    private static bool IsValidEmail(string email)
    {
        try
        {
            var address = new MailAddress(email);
            return string.Equals(address.Address, email, StringComparison.OrdinalIgnoreCase);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}

public sealed class CancelInvitationHandler(
    UserSyncService userSync,
    ITeamRepository teams)
{
    public async Task<Result> HandleAsync(
        CallerIdentity caller,
        Guid teamId,
        Guid invitationId,
        CancellationToken ct)
    {
        var user = await userSync.EnsureUserAsync(caller, ct);
        var team = await teams.GetWithMembersAndInvitationsAsync(teamId, ct);

        var membership = team?.Members.FirstOrDefault(m => m.UserId == user.Id);
        if (team is null || membership is null)
        {
            return Result.Failure(AppError.NotFound($"Team {teamId} was not found."));
        }

        if (membership.Role != TeamRole.Admin)
        {
            return Result.Failure(AppError.Forbidden());
        }

        var invitation = team.Invitations.FirstOrDefault(i => i.Id == invitationId);
        if (invitation is null)
        {
            return Result.Failure(AppError.NotFound($"Invitation {invitationId} was not found."));
        }

        teams.RemoveInvitation(invitation);
        await teams.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed class AcceptInvitationHandler(
    UserSyncService userSync,
    ITeamRepository teams,
    ILimitLock limitLock,
    TimeProvider clock)
{
    public async Task<Result<TeamResponse>> HandleAsync(
        CallerIdentity caller,
        Guid invitationId,
        CancellationToken ct)
    {
        var user = await userSync.EnsureUserAsync(caller, ct);
        return await limitLock.RunAsync(user.Id, async () =>
        {
            var now = clock.GetUtcNow();
            var invitation = await teams.GetInvitationByIdAsync(invitationId, ct);

            if (invitation is null ||
                invitation.ExpiresAtUtc <= now ||
                user.Email is null ||
                !string.Equals(invitation.Email, user.Email, StringComparison.OrdinalIgnoreCase))
            {
                return Result<TeamResponse>.Failure(AppError.NotFound($"Invitation {invitationId} was not found."));
            }

            var team = await teams.GetWithMembersAsync(invitation.TeamId, ct);
            if (team is null)
            {
                return Result<TeamResponse>.Failure(AppError.NotFound($"Invitation {invitationId} was not found."));
            }

            if (team.Members.All(m => m.UserId != user.Id))
            {
                if (await teams.CountTeamsForUserAsync(user.Id, ct) >= FreePlanLimits.MaxTeamsPerUser)
                {
                    return Result<TeamResponse>.Failure(TeamRules.TooManyTeams());
                }

                team.Members.Add(new TeamMember
                {
                    TeamId = team.Id,
                    UserId = user.Id,
                    Role = TeamRole.Member,
                    JoinedAtUtc = now,
                    User = user
                });
            }

            teams.RemoveInvitation(invitation);
            await teams.SaveChangesAsync(ct);

            return Result<TeamResponse>.Success(TeamMappings.ToResponse(team));
        }, ct);
    }
}

public sealed class DeclineInvitationHandler(
    UserSyncService userSync,
    ITeamRepository teams,
    TimeProvider clock)
{
    public async Task<Result> HandleAsync(
        CallerIdentity caller,
        Guid invitationId,
        CancellationToken ct)
    {
        var user = await userSync.EnsureUserAsync(caller, ct);
        var now = clock.GetUtcNow();
        var invitation = await teams.GetInvitationByIdAsync(invitationId, ct);

        if (invitation is null ||
            invitation.ExpiresAtUtc <= now ||
            user.Email is null ||
            !string.Equals(invitation.Email, user.Email, StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure(AppError.NotFound($"Invitation {invitationId} was not found."));
        }

        teams.RemoveInvitation(invitation);
        await teams.SaveChangesAsync(ct);
        return Result.Success();
    }
}
