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

    Task SaveChangesAsync(CancellationToken ct);
}
