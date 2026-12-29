using Microsoft.EntityFrameworkCore;
using Yuzuy.Application.AccessTokens;
using Yuzuy.Application.Common;
using Yuzuy.Application.Monitors;
using Yuzuy.Domain.Teams;

namespace Yuzuy.Infrastructure.Persistence;

public sealed class AccessTokenRepository(YuzuyDbContext db) : IAccessTokenRepository
{
    private IQueryable<AccessToken> Tokens(Guid teamId, Guid userId) =>
        db.AccessTokens.Where(t => t.TeamId == teamId && t.UserId == userId);

    public async Task<IReadOnlyList<AccessToken>> ListAsync(Guid teamId, Guid userId, CancellationToken ct) =>
        await Tokens(teamId, userId)
            .AsNoTracking()
            .OrderByDescending(t => t.CreatedAtUtc)
            .ToListAsync(ct);

    public Task<int> CountAsync(Guid teamId, Guid userId, CancellationToken ct) =>
        Tokens(teamId, userId).CountAsync(ct);

    public async Task AddAsync(AccessToken token, CancellationToken ct)
    {
        db.AccessTokens.Add(token);
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> DeleteAsync(Guid teamId, Guid userId, Guid tokenId, CancellationToken ct) =>
        await Tokens(teamId, userId).Where(t => t.Id == tokenId).ExecuteDeleteAsync(ct) > 0;

    // Without a TeamId: the token itself is the credential, and says which team it is for.
    public Task<AccessTokenGrant?> FindGrantAsync(byte[] tokenHash, DateTimeOffset nowUtc, CancellationToken ct) =>
        db.AccessTokens
            .Where(t => t.TokenHash == tokenHash && t.ExpiresAtUtc > nowUtc)
            .Join(db.Users, t => t.UserId, u => u.Id, (t, u) =>
                new AccessTokenGrant(t.Id, t.TeamId, u.EntraOid, t.Scope, t.LastUsedAtUtc))
            .FirstOrDefaultAsync(ct);

    public Task SetLastUsedAsync(Guid tokenId, DateTimeOffset usedAtUtc, CancellationToken ct) =>
        db.AccessTokens
            .Where(t => t.Id == tokenId)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.LastUsedAtUtc, usedAtUtc), ct);

    public async Task<CurrentAccessTokenResponse?> GetCurrentAsync(Guid tokenId, CancellationToken ct)
    {
        var row = await db.AccessTokens
            .Where(t => t.Id == tokenId)
            .Join(db.Teams, t => t.TeamId, team => team.Id, (t, team) =>
                new { t.Id, t.Name, t.Scope, t.ExpiresAtUtc, t.TeamId, TeamName = team.Name })
            .FirstOrDefaultAsync(ct);

        return row is null
            ? null
            : new CurrentAccessTokenResponse(
                row.Id, row.Name, MonitorEnums.ToApi(row.Scope), row.ExpiresAtUtc, row.TeamId, row.TeamName);
    }
}
