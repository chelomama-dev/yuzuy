using Yuzuy.Application.Common;
using Yuzuy.Application.Me;

namespace Yuzuy.Application.Teams;

/// <summary>The membership check in front of every team-scoped resource (ADR 0002).</summary>
public sealed class TeamAccessService(UserSyncService userSync, ITeamRepository teams)
{
    /// <summary>Not-found for non-members too, so team ids can't be probed.</summary>
    public async Task<Result> RequireMemberAsync(CallerIdentity caller, Guid teamId, CancellationToken ct)
    {
        var user = await userSync.EnsureUserAsync(caller, ct);
        return await teams.IsMemberAsync(teamId, user.Id, ct)
            ? Result.Success()
            : Result.Failure(AppError.NotFound($"Team {teamId} was not found."));
    }
}
