using Microsoft.EntityFrameworkCore;
using Yuzuy.Application.Common;
using Yuzuy.Domain.Users;

namespace Yuzuy.Infrastructure.Persistence;

public sealed class UserRepository(YuzuyDbContext db) : IUserRepository
{
    public Task<User?> GetByEntraOidAsync(string entraOid, CancellationToken ct) =>
        db.Users.FirstOrDefaultAsync(u => u.EntraOid == entraOid, ct);

    public Task<User?> GetByIdAsync(Guid userId, CancellationToken ct) =>
        db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);

    public async Task AddAsync(User user, CancellationToken ct) =>
        await db.Users.AddAsync(user, ct);

    public Task<Device?> GetDeviceByInstallationIdAsync(Guid installationId, CancellationToken ct) =>
        db.Devices.FirstOrDefaultAsync(d => d.InstallationId == installationId, ct);

    public async Task AddDeviceAsync(Device device, CancellationToken ct) =>
        await db.Devices.AddAsync(device, ct);

    public void RemoveDevice(Device device) => db.Devices.Remove(device);

    public async Task TrimDevicesAsync(Device device, int maxPerUser, CancellationToken ct)
    {
        await db.Devices
            .Where(d => d.PushToken == device.PushToken && d.InstallationId != device.InstallationId)
            .ExecuteDeleteAsync(ct);

        await db.Devices
            .Where(d => d.UserId == device.UserId && d.InstallationId != device.InstallationId)
            .OrderByDescending(d => d.LastSeenAtUtc)
            .Skip(maxPerUser - 1)
            .ExecuteDeleteAsync(ct);
    }

    public void RemoveUser(User user) => db.Users.Remove(user);

    public Task DisableEmailAlertsAsync(Guid userId, CancellationToken ct) =>
        db.Users
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.EmailAlertsEnabled, false), ct);

    public async Task<bool> TryUseManualCheckAsync(Guid userId, DateOnly todayUtc, int dailyLimit, CancellationToken ct)
    {
        // SQL Server evaluates every SET expression against the row before the update.
        var updated = await db.Users
            .Where(u => u.Id == userId && (u.ManualChecksDayUtc != todayUtc || u.ManualChecksUsed < dailyLimit))
            .ExecuteUpdateAsync(
                s => s
                    .SetProperty(u => u.ManualChecksUsed, u => u.ManualChecksDayUtc == todayUtc ? u.ManualChecksUsed + 1 : 1)
                    .SetProperty(u => u.ManualChecksDayUtc, todayUtc),
                ct);
        return updated == 1;
    }

    public async Task<bool> TryUseChannelTestAsync(Guid userId, DateOnly todayUtc, int dailyLimit, CancellationToken ct) =>
        await db.Users
            .Where(u => u.Id == userId && (u.ChannelTestsDayUtc != todayUtc || u.ChannelTestsUsed < dailyLimit))
            .ExecuteUpdateAsync(
                s => s
                    .SetProperty(u => u.ChannelTestsUsed, u => u.ChannelTestsDayUtc == todayUtc ? u.ChannelTestsUsed + 1 : 1)
                    .SetProperty(u => u.ChannelTestsDayUtc, todayUtc),
                ct) == 1;

    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
