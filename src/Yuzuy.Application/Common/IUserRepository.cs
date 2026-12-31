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

    /// <summary>
    /// Once <paramref name="device"/> is saved, deletes any other registration of its push token and its user's oldest
    /// devices beyond <paramref name="maxPerUser"/>.
    /// </summary>
    Task TrimDevicesAsync(Device device, int maxPerUser, CancellationToken ct);

    void RemoveUser(User user);

    /// <summary>
    /// Takes one on-demand check from the user's daily allowance in a single atomic update, so parallel requests and
    /// several API replicas can't go past it. False when the allowance for <paramref name="todayUtc"/> is used up.
    /// </summary>
    Task<bool> TryUseManualCheckAsync(Guid userId, DateOnly todayUtc, int dailyLimit, CancellationToken ct);

    /// <summary>Same as <see cref="TryUseManualCheckAsync"/>, for test messages to alert channels.</summary>
    Task<bool> TryUseChannelTestAsync(Guid userId, DateOnly todayUtc, int dailyLimit, CancellationToken ct);

    /// <summary>Turns email alerts off in a single update; no-op when the user doesn't exist.</summary>
    Task DisableEmailAlertsAsync(Guid userId, CancellationToken ct);

    Task SaveChangesAsync(CancellationToken ct);
}
