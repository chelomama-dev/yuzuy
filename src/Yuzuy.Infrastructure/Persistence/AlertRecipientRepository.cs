using Microsoft.EntityFrameworkCore;
using Yuzuy.Application.Alerts;
using Yuzuy.Application.Monitors;

namespace Yuzuy.Infrastructure.Persistence;

public sealed class AlertRecipientRepository(YuzuyDbContext db) : IAlertRecipientRepository
{
    public async Task<IReadOnlyList<TeamAlertRecipient>> GetTeamRecipientsAsync(Guid teamId, CancellationToken ct)
    {
        var members = await (
                from m in db.TeamMembers.AsNoTracking()
                where m.TeamId == teamId
                join u in db.Users.AsNoTracking() on m.UserId equals u.Id
                select new
                {
                    m.UserId,
                    u.TimeZone,
                    u.Language,
                    u.QuietHoursStart,
                    u.QuietHoursEnd
                })
            .ToListAsync(ct);

        if (members.Count == 0)
        {
            return [];
        }

        var userIds = members.Select(m => m.UserId).ToList();
        var devices = await db.Users
            .AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .SelectMany(u => db.Devices
                .Where(d => d.UserId == u.Id)
                .OrderByDescending(d => d.LastSeenAtUtc)
                .Take(FreePlanLimits.MaxDevicesPerUser))
            .Select(d => new { d.UserId, d.InstallationId, d.Platform, d.PushToken })
            .ToListAsync(ct);

        var devicesByUser = devices
            .GroupBy(d => d.UserId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<RecipientDevice>)g
                    .Select(d => new RecipientDevice(d.InstallationId, d.Platform, d.PushToken))
                    .ToList());

        return members
            .Select(m => new TeamAlertRecipient(
                m.UserId,
                m.TimeZone,
                m.Language,
                m.QuietHoursStart,
                m.QuietHoursEnd,
                devicesByUser.TryGetValue(m.UserId, out var userDevices) ? userDevices : []))
            .ToList();
    }

    public Task DeleteDevicesAsync(IReadOnlyCollection<Guid> installationIds, CancellationToken ct) =>
        installationIds.Count == 0
            ? Task.CompletedTask
            : db.Devices
                .Where(d => installationIds.Contains(d.InstallationId))
                .ExecuteDeleteAsync(ct);
}
