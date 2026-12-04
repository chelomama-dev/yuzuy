using Yuzuy.Domain.Users;

namespace Yuzuy.Application.Common;

public interface IUserRepository
{
    Task<User?> GetByEntraOidAsync(string entraOid, CancellationToken ct);

    Task<User?> GetByIdAsync(Guid userId, CancellationToken ct);

    Task AddAsync(User user, CancellationToken ct);

    Task<Device?> GetDeviceByInstallationIdAsync(Guid installationId, CancellationToken ct);

    Task AddDeviceAsync(Device device, CancellationToken ct);

    void RemoveDevice(Device device);

    void RemoveUser(User user);

    /// <summary>
    /// Takes one on-demand check from the user's daily allowance in a single atomic update, so parallel requests and
    /// several API replicas can't go past it. False when the allowance for <paramref name="todayUtc"/> is used up.
    /// </summary>
    Task<bool> TryUseManualCheckAsync(Guid userId, DateOnly todayUtc, int dailyLimit, CancellationToken ct);

    Task SaveChangesAsync(CancellationToken ct);
}
