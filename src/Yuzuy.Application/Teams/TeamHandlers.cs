using Yuzuy.Application.Common;
using Yuzuy.Application.Me;
using Yuzuy.Application.Monitors;
using Yuzuy.Domain.Teams;

namespace Yuzuy.Application.Teams;

internal static class TeamMappings
{
    public static string ToApiRole(TeamRole role) => role == TeamRole.Admin ? "admin" : "member";

    public static bool TryParseRole(string? role, out TeamRole parsed)
    {
        if (string.Equals(role?.Trim(), "admin", StringComparison.OrdinalIgnoreCase))
        {
            parsed = TeamRole.Admin;
            return true;
        }

        if (string.Equals(role?.Trim(), "member", StringComparison.OrdinalIgnoreCase))
        {
            parsed = TeamRole.Member;
            return true;
        }

        parsed = default;
        return false;
    }

    public static TeamResponse ToResponse(Team team)
    {
        var members = team.Members
            .OrderByDescending(m => m.Role)
            .ThenBy(m => m.User?.DisplayName ?? m.User?.Email ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            .Select(m => new TeamMemberDto(
                m.UserId,
                m.User?.DisplayName,
                m.User?.Email,
                ToApiRole(m.Role),
                m.JoinedAtUtc))
            .ToList();

        return new TeamResponse(team.Id, team.Name, team.CreatedAtUtc, members);
    }
}

internal static class TeamRules
{
    public static AppError TooManyTeams() =>
        AppError.Conflict(UserMessages.UserTeamLimit(FreePlanLimits.MaxTeamsPerUser));
}

public sealed class CreateTeamHandler(
    UserSyncService userSync,
    ITeamRepository teams,
    ILimitLock limitLock,
    TimeProvider clock)
{
    public async Task<Result<TeamResponse>> HandleAsync(
        CallerIdentity caller,
        string? name,
        CancellationToken ct)
    {
        var trimmed = name?.Trim();
        if (string.IsNullOrWhiteSpace(trimmed) || trimmed.Length > 80)
        {
            return Result<TeamResponse>.Failure(
                AppError.Validation("name", "Team name must be between 1 and 80 characters."));
        }

        var user = await userSync.EnsureUserAsync(caller, ct);
        var now = clock.GetUtcNow();

        var team = new Team
        {
            Name = trimmed,
            CreatedAtUtc = now,
            Members =
            [
                new TeamMember
                {
                    UserId = user.Id,
                    Role = TeamRole.Admin,
                    JoinedAtUtc = now,
                    User = user
                }
            ]
        };

        return await limitLock.RunAsync(user.Id, async () =>
        {
            if (await teams.CountTeamsForUserAsync(user.Id, ct) >= FreePlanLimits.MaxTeamsPerUser)
            {
                return Result<TeamResponse>.Failure(TeamRules.TooManyTeams());
            }

            await teams.AddTeamAsync(team, ct);
            await teams.SaveChangesAsync(ct);

            return Result<TeamResponse>.Success(TeamMappings.ToResponse(team));
        }, ct);
    }
}

public sealed class GetTeamHandler(
    UserSyncService userSync,
    ITeamRepository teams)
{
    public async Task<Result<TeamResponse>> HandleAsync(
        CallerIdentity caller,
        Guid teamId,
        CancellationToken ct)
    {
        var user = await userSync.EnsureUserAsync(caller, ct);
        var team = await teams.GetWithMembersAsync(teamId, ct);

        if (team is null || team.Members.All(m => m.UserId != user.Id))
        {
            return Result<TeamResponse>.Failure(AppError.NotFound($"Team {teamId} was not found."));
        }

        return Result<TeamResponse>.Success(TeamMappings.ToResponse(team));
    }
}

public sealed class RenameTeamHandler(
    UserSyncService userSync,
    ITeamRepository teams)
{
    public async Task<Result<TeamResponse>> HandleAsync(
        CallerIdentity caller,
        Guid teamId,
        string? name,
        CancellationToken ct)
    {
        var user = await userSync.EnsureUserAsync(caller, ct);
        var team = await teams.GetWithMembersAsync(teamId, ct);

        var membership = team?.Members.FirstOrDefault(m => m.UserId == user.Id);
        if (team is null || membership is null)
        {
            return Result<TeamResponse>.Failure(AppError.NotFound($"Team {teamId} was not found."));
        }

        if (membership.Role != TeamRole.Admin)
        {
            return Result<TeamResponse>.Failure(AppError.Forbidden());
        }

        var trimmed = name?.Trim();
        if (string.IsNullOrWhiteSpace(trimmed) || trimmed.Length > 80)
        {
            return Result<TeamResponse>.Failure(
                AppError.Validation("name", "Team name must be between 1 and 80 characters."));
        }

        team.Name = trimmed;
        await teams.SaveChangesAsync(ct);

        return Result<TeamResponse>.Success(TeamMappings.ToResponse(team));
    }
}

public sealed class ChangeMemberRoleHandler(
    UserSyncService userSync,
    ITeamRepository teams,
    ILimitLock limitLock)
{
    public async Task<Result> HandleAsync(
        CallerIdentity caller,
        Guid teamId,
        Guid targetUserId,
        string? role,
        CancellationToken ct)
    {
        var user = await userSync.EnsureUserAsync(caller, ct);
        // Locked, so the admin count can't change before saving and the target can't send an invitation meanwhile.
        var result = await limitLock.RunAsync(teamId, async () =>
        {
            var team = await teams.GetWithMembersAsync(teamId, ct);

            var callerMembership = team?.Members.FirstOrDefault(m => m.UserId == user.Id);
            if (team is null || callerMembership is null)
            {
                return Result<bool>.Failure(AppError.NotFound($"Team {teamId} was not found."));
            }

            if (callerMembership.Role != TeamRole.Admin)
            {
                return Result<bool>.Failure(AppError.Forbidden());
            }

            if (!TeamMappings.TryParseRole(role, out var newRole))
            {
                return Result<bool>.Failure(AppError.Validation("role", "Role must be 'admin' or 'member'."));
            }

            var target = team.Members.FirstOrDefault(m => m.UserId == targetUserId);
            if (target is null)
            {
                return Result<bool>.Failure(AppError.NotFound($"Member {targetUserId} was not found in team {teamId}."));
            }

            if (target.Role == TeamRole.Admin && newRole == TeamRole.Member)
            {
                var adminCount = team.Members.Count(m => m.Role == TeamRole.Admin);
                if (adminCount <= 1)
                {
                    return Result<bool>.Failure(
                        AppError.Conflict(UserMessages.TeamNeedsAnAdmin));
                }

                await teams.DeleteInvitationsSentByAsync(teamId, targetUserId, ct);
            }

            target.Role = newRole;
            await teams.SaveChangesAsync(ct);
            return Result<bool>.Success(true);
        }, ct);

        return new Result(result.Error);
    }
}

public sealed class RemoveMemberHandler(
    UserSyncService userSync,
    ITeamRepository teams,
    ILimitLock limitLock)
{
    public async Task<Result> HandleAsync(
        CallerIdentity caller,
        Guid teamId,
        Guid targetUserId,
        CancellationToken ct)
    {
        var user = await userSync.EnsureUserAsync(caller, ct);
        // Locked, so the admin count can't change before saving and the target can't send an invitation meanwhile.
        var result = await limitLock.RunAsync(teamId, async () =>
        {
            var team = await teams.GetWithMembersAsync(teamId, ct);

            var callerMembership = team?.Members.FirstOrDefault(m => m.UserId == user.Id);
            if (team is null || callerMembership is null)
            {
                return Result<bool>.Failure(AppError.NotFound($"Team {teamId} was not found."));
            }

            var isSelf = user.Id == targetUserId;
            if (!isSelf && callerMembership.Role != TeamRole.Admin)
            {
                return Result<bool>.Failure(AppError.Forbidden());
            }

            var target = team.Members.FirstOrDefault(m => m.UserId == targetUserId);
            if (target is null)
            {
                return Result<bool>.Failure(AppError.NotFound($"Member {targetUserId} was not found in team {teamId}."));
            }

            if (team.Members.Count == 1)
            {
                teams.RemoveTeam(team);
                await teams.SaveChangesAsync(ct);
                return Result<bool>.Success(true);
            }

            if (target.Role == TeamRole.Admin && team.Members.Count(m => m.Role == TeamRole.Admin) <= 1)
            {
                return Result<bool>.Failure(
                    AppError.Conflict(UserMessages.AssignAdminBeforeLeaving));
            }

            await teams.DeleteInvitationsSentByAsync(teamId, targetUserId, ct);
            team.Members.Remove(target);
            await teams.SaveChangesAsync(ct);
            return Result<bool>.Success(true);
        }, ct);

        return new Result(result.Error);
    }
}
