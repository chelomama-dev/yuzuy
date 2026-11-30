using Yuzuy.Application.Common;
using Yuzuy.Domain.Users;

namespace Yuzuy.Application.Me;

public sealed class UserSyncService(IUserRepository users, TimeProvider clock)
{
    public async Task<User> EnsureUserAsync(CallerIdentity caller, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var normalizedEmail = User.NormalizeEmail(caller.Email);
        var displayName = string.IsNullOrWhiteSpace(caller.DisplayName) ? null : caller.DisplayName.Trim();

        var user = await users.GetByEntraOidAsync(caller.EntraOid, ct);
        if (user is null)
        {
            user = new User
            {
                EntraOid = caller.EntraOid,
                Email = normalizedEmail,
                DisplayName = displayName,
                TimeZone = "UTC",
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };
            await users.AddAsync(user, ct);
            await users.SaveChangesAsync(ct);
            return user;
        }

        var changed = false;
        if (normalizedEmail is not null && !string.Equals(user.Email, normalizedEmail, StringComparison.Ordinal))
        {
            user.Email = normalizedEmail;
            changed = true;
        }

        if (displayName is not null && !string.Equals(user.DisplayName, displayName, StringComparison.Ordinal))
        {
            user.DisplayName = displayName;
            changed = true;
        }

        if (changed)
        {
            user.UpdatedAtUtc = now;
            await users.SaveChangesAsync(ct);
        }

        return user;
    }
}
