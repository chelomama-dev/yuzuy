using Yuzuy.Application.AccessTokens;
using Yuzuy.Domain.Teams;

namespace Yuzuy.Application.Common;

public interface IAccessTokenRepository
{
    /// <summary>The user's tokens in the team, expired ones included, newest first.</summary>
    Task<IReadOnlyList<AccessToken>> ListAsync(Guid teamId, Guid userId, CancellationToken ct);

    Task<int> CountAsync(Guid teamId, Guid userId, CancellationToken ct);

    Task AddAsync(AccessToken token, CancellationToken ct);

    /// <summary>False when the user has no such token in the team.</summary>
    Task<bool> DeleteAsync(Guid teamId, Guid userId, Guid tokenId, CancellationToken ct);

    /// <summary>Null when no token has that hash or it has expired.</summary>
    Task<AccessTokenGrant?> FindGrantAsync(byte[] tokenHash, DateTimeOffset nowUtc, CancellationToken ct);

    Task SetLastUsedAsync(Guid tokenId, DateTimeOffset usedAtUtc, CancellationToken ct);

    Task<CurrentAccessTokenResponse?> GetCurrentAsync(Guid tokenId, CancellationToken ct);
}
