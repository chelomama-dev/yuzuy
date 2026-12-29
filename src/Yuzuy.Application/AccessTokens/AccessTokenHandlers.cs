using Yuzuy.Application.Common;
using Yuzuy.Application.Me;
using Yuzuy.Application.Monitors;
using Yuzuy.Domain.Teams;

namespace Yuzuy.Application.AccessTokens;

public sealed class ListAccessTokensHandler(UserSyncService userSync, IAccessTokenRepository tokens)
{
    public async Task<AccessTokenListResponse> HandleAsync(CallerIdentity caller, Guid teamId, CancellationToken ct)
    {
        var user = await userSync.EnsureUserAsync(caller, ct);
        var items = await tokens.ListAsync(teamId, user.Id, ct);
        return new AccessTokenListResponse(items.Select(t => new AccessTokenResponse(
            t.Id,
            t.Name,
            MonitorEnums.ToApi(t.Scope),
            t.CreatedAtUtc,
            t.ExpiresAtUtc,
            t.LastUsedAtUtc)).ToList());
    }
}

public sealed class CreateAccessTokenHandler(
    UserSyncService userSync,
    ITeamRepository teams,
    IAccessTokenRepository tokens,
    ILimitLock limitLock,
    TimeProvider clock)
{
    public const int DefaultExpiryDays = 90;
    public const int MaxExpiryDays = 365;

    public async Task<Result<CreatedAccessTokenResponse>> HandleAsync(
        CallerIdentity caller,
        Guid teamId,
        CreateAccessTokenRequest request,
        CancellationToken ct)
    {
        var errors = new Dictionary<string, string[]>();
        var name = request.Name?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 80)
        {
            errors["name"] = ["Token name must be between 1 and 80 characters."];
        }

        if (!MonitorEnums.TryParse<AccessTokenScope>(request.Scope, out var scope))
        {
            errors["scope"] = ["Scope must be 'read' or 'write'."];
        }

        var expiresInDays = request.ExpiresInDays ?? DefaultExpiryDays;
        if (expiresInDays is < 1 or > MaxExpiryDays)
        {
            errors["expiresInDays"] = [$"Must be between 1 and {MaxExpiryDays}."];
        }

        if (errors.Count > 0)
        {
            return Result<CreatedAccessTokenResponse>.Failure(AppError.Validation(errors));
        }

        var user = await userSync.EnsureUserAsync(caller, ct);

        // The team's lock, the one that removing a member takes: the membership can't go away before saving.
        return await limitLock.RunAsync(teamId, async () =>
        {
            if (!await teams.IsMemberAsync(teamId, user.Id, ct))
            {
                return Result<CreatedAccessTokenResponse>.Failure(AppError.NotFound($"Team {teamId} was not found."));
            }

            if (await tokens.CountAsync(teamId, user.Id, ct) >= FreePlanLimits.MaxAccessTokensPerMember)
            {
                return Result<CreatedAccessTokenResponse>.Failure(
                    AppError.Conflict(UserMessages.AccessTokenLimit(FreePlanLimits.MaxAccessTokensPerMember)));
            }

            var secret = AccessTokenSecret.Create();
            var now = clock.GetUtcNow();
            var token = new AccessToken
            {
                TeamId = teamId,
                UserId = user.Id,
                Name = name!,
                Scope = scope,
                TokenHash = AccessTokenSecret.Hash(secret),
                CreatedAtUtc = now,
                ExpiresAtUtc = now.AddDays(expiresInDays)
            };
            await tokens.AddAsync(token, ct);

            return Result<CreatedAccessTokenResponse>.Success(new CreatedAccessTokenResponse(
                token.Id, token.Name, MonitorEnums.ToApi(token.Scope), token.CreatedAtUtc, token.ExpiresAtUtc, secret));
        }, ct);
    }
}

public sealed class RevokeAccessTokenHandler(UserSyncService userSync, IAccessTokenRepository tokens)
{
    public async Task<Result> HandleAsync(CallerIdentity caller, Guid teamId, Guid tokenId, CancellationToken ct)
    {
        var user = await userSync.EnsureUserAsync(caller, ct);
        return await tokens.DeleteAsync(teamId, user.Id, tokenId, ct)
            ? Result.Success()
            : Result.Failure(AppError.NotFound($"Access token {tokenId} was not found."));
    }
}

public sealed class GetCurrentAccessTokenHandler(IAccessTokenRepository tokens)
{
    public async Task<Result<CurrentAccessTokenResponse>> HandleAsync(Guid tokenId, CancellationToken ct) =>
        await tokens.GetCurrentAsync(tokenId, ct) is { } current
            ? Result<CurrentAccessTokenResponse>.Success(current)
            : Result<CurrentAccessTokenResponse>.Failure(AppError.NotFound($"Access token {tokenId} was not found."));
}

/// <summary>Turns a well-formed token into the user and team it acts for.</summary>
public sealed class AccessTokenAuthenticator(IAccessTokenRepository tokens, TimeProvider clock)
{
    /// <summary>"Last used" is for spotting forgotten tokens, so a busy one costs at most a write per hour.</summary>
    private static readonly TimeSpan LastUsedPrecision = TimeSpan.FromHours(1);

    public async Task<AccessTokenGrant?> AuthenticateAsync(string token, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var grant = await tokens.FindGrantAsync(AccessTokenSecret.Hash(token), now, ct);
        if (grant is not null && (grant.LastUsedAtUtc is not { } lastUsed || now - lastUsed >= LastUsedPrecision))
        {
            await tokens.SetLastUsedAsync(grant.TokenId, now, ct);
        }

        return grant;
    }
}
