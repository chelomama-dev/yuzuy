using Microsoft.EntityFrameworkCore;
using Yuzuy.Application.Alerts.Channels;
using Yuzuy.Domain.Notifications;

namespace Yuzuy.Infrastructure.Persistence;

public sealed class AlertChannelRepository(YuzuyDbContext db) : IAlertChannelRepository
{
    public async Task<IReadOnlyList<AlertChannel>> ListAsync(Guid teamId, CancellationToken ct) =>
        await db.AlertChannels
            .AsNoTracking()
            .Where(c => c.TeamId == teamId)
            .OrderBy(c => c.CreatedAtUtc)
            .ToListAsync(ct);

    public Task<AlertChannel?> GetAsync(Guid teamId, Guid channelId, CancellationToken ct) =>
        db.AlertChannels.AsNoTracking().FirstOrDefaultAsync(c => c.TeamId == teamId && c.Id == channelId, ct);

    public Task<int> CountAsync(Guid teamId, CancellationToken ct) =>
        db.AlertChannels.CountAsync(c => c.TeamId == teamId, ct);

    public async Task AddAsync(AlertChannel channel, CancellationToken ct)
    {
        db.AlertChannels.Add(channel);
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> DeleteAsync(Guid teamId, Guid channelId, CancellationToken ct) =>
        await db.AlertChannels.Where(c => c.TeamId == teamId && c.Id == channelId).ExecuteDeleteAsync(ct) > 0;

    // Without a TeamId from here on: the caller already holds the channel, from its team or from the outbox.
    public Task SetSentAsync(Guid channelId, DateTimeOffset sentAtUtc, CancellationToken ct) =>
        db.AlertChannels
            .Where(c => c.Id == channelId)
            .ExecuteUpdateAsync(
                s => s
                    .SetProperty(c => c.LastSentAtUtc, sentAtUtc)
                    .SetProperty(c => c.LastError, (string?)null)
                    .SetProperty(c => c.DisabledAtUtc, (DateTimeOffset?)null),
                ct);

    public Task SetErrorAsync(Guid channelId, string error, CancellationToken ct) =>
        db.AlertChannels
            .Where(c => c.Id == channelId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.LastError, error), ct);

    public async Task DisableAsync(Guid channelId, string error, DateTimeOffset nowUtc, CancellationToken ct)
    {
        await db.AlertChannels
            .Where(c => c.Id == channelId)
            .ExecuteUpdateAsync(
                s => s.SetProperty(c => c.LastError, error).SetProperty(c => c.DisabledAtUtc, nowUtc), ct);
        await db.ChannelOutbox.Where(m => m.ChannelId == channelId).ExecuteDeleteAsync(ct);
    }
}
