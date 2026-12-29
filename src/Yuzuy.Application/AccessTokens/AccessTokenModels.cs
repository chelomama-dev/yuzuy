using Yuzuy.Domain.Teams;

namespace Yuzuy.Application.AccessTokens;

public sealed record CreateAccessTokenRequest(string? Name, string? Scope, int? ExpiresInDays);

public sealed record AccessTokenResponse(
    Guid TokenId,
    string Name,
    string Scope,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? LastUsedAt);

public sealed record AccessTokenListResponse(IReadOnlyList<AccessTokenResponse> Tokens);

/// <summary>The only response that carries the token itself.</summary>
public sealed record CreatedAccessTokenResponse(
    Guid TokenId,
    string Name,
    string Scope,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    string Token)
{
    // A record prints every property by default.
    public override string ToString() => $"CreatedAccessTokenResponse {{ TokenId = {TokenId} }}";
}

/// <summary>What a token says about itself, so its holder knows which team it works on.</summary>
public sealed record CurrentAccessTokenResponse(
    Guid TokenId,
    string Name,
    string Scope,
    DateTimeOffset ExpiresAt,
    Guid TeamId,
    string TeamName);

/// <summary>A valid token and the user it acts for.</summary>
public sealed record AccessTokenGrant(
    Guid TokenId,
    Guid TeamId,
    string EntraOid,
    AccessTokenScope Scope,
    DateTimeOffset? LastUsedAtUtc);
