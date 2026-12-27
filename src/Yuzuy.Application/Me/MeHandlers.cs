using System.Globalization;
using Yuzuy.Application.Alerts.Email;
using Yuzuy.Application.Common;
using Yuzuy.Application.Monitors;
using Yuzuy.Application.Me.IdentityDeletions;
using Yuzuy.Domain.Teams;
using Yuzuy.Domain.Users;

namespace Yuzuy.Application.Me;

public sealed class GetMeHandler(
    UserSyncService userSync,
    ITeamRepository teams,
    TimeProvider clock)
{
    public async Task<MeResponse> HandleAsync(CallerIdentity caller, CancellationToken ct)
    {
        var user = await userSync.EnsureUserAsync(caller, ct);
        return await BuildResponseAsync(user, ct);
    }

    internal async Task<MeResponse> BuildResponseAsync(User user, CancellationToken ct)
    {
        var userTeams = await teams.GetTeamsForUserAsync(user.Id, ct);
        IReadOnlyList<UserInvitationSummary> invitations = user.Email is null
            ? []
            : await teams.GetOpenInvitationsForEmailAsync(user.Email, user.Id, clock.GetUtcNow(), ct);

        return new MeResponse(
            user.Id,
            user.DisplayName,
            user.Email,
            user.Language,
            user.TimeZone ?? "UTC",
            user.TimeZone is not null,
            user.QuietHoursStart,
            user.QuietHoursEnd,
            user.EmailAlertsEnabled,
            userTeams,
            invitations);
    }
}

public sealed class UpdateMeHandler(
    UserSyncService userSync,
    IUserRepository users,
    GetMeHandler getMe,
    TimeProvider clock)
{
    public async Task<Result<MeResponse>> HandleAsync(
        CallerIdentity caller,
        UpdateMeRequest request,
        CancellationToken ct)
    {
        var user = await userSync.EnsureUserAsync(caller, ct);
        var errors = new Dictionary<string, string[]>();

        var nextTimeZone = user.TimeZone;
        if (request.TimeZone is not null)
        {
            var tz = request.TimeZone.Trim();
            if (string.IsNullOrWhiteSpace(tz) || !TimeZoneInfo.TryFindSystemTimeZoneById(tz, out _))
            {
                errors["timeZone"] = ["Invalid IANA time zone identifier."];
            }
            else
            {
                nextTimeZone = tz;
            }
        }

        var nextLanguage = user.Language;
        if (request.Language is not null)
        {
            var language = request.Language.Trim().ToLowerInvariant();
            if (!UserLanguages.IsSupported(language))
            {
                errors["language"] = [$"Must be one of: {string.Join(", ", UserLanguages.All)}."];
            }
            else
            {
                nextLanguage = language;
            }
        }

        var nextStart = request.HasQuietHoursStart ? request.QuietHoursStart?.Trim() : user.QuietHoursStart;
        var nextEnd = request.HasQuietHoursEnd ? request.QuietHoursEnd?.Trim() : user.QuietHoursEnd;

        if ((nextStart is null) != (nextEnd is null))
        {
            errors["quietHours"] = ["Both quietHoursStart and quietHoursEnd must be provided together, or both null."];
        }
        else if (nextStart is not null && nextEnd is not null)
        {
            if (!IsValidWallTime(nextStart))
            {
                errors["quietHoursStart"] = ["Must be a valid HH:mm time (00:00–23:59)."];
            }

            if (!IsValidWallTime(nextEnd))
            {
                errors["quietHoursEnd"] = ["Must be a valid HH:mm time (00:00–23:59)."];
            }
        }

        if (errors.Count > 0)
        {
            return Result<MeResponse>.Failure(AppError.Validation(errors));
        }

        user.TimeZone = nextTimeZone;
        user.Language = nextLanguage;
        user.QuietHoursStart = nextStart;
        user.QuietHoursEnd = nextEnd;
        if (request.EmailAlertsEnabled is { } emailAlertsEnabled)
        {
            user.EmailAlertsEnabled = emailAlertsEnabled;
        }

        user.UpdatedAtUtc = clock.GetUtcNow();

        await users.SaveChangesAsync(ct);

        var response = await getMe.BuildResponseAsync(user, ct);
        return Result<MeResponse>.Success(response);
    }

    public static bool IsValidWallTime(string value) =>
        value.Length == 5 &&
        TimeOnly.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
}

public sealed class RegisterDeviceHandler(
    UserSyncService userSync,
    IUserRepository users,
    ILimitLock limitLock,
    TimeProvider clock)
{
    public async Task<Result> HandleAsync(
        CallerIdentity caller,
        Guid installationId,
        RegisterDeviceRequest request,
        CancellationToken ct)
    {
        var platform = request.Platform?.Trim().ToLowerInvariant();
        var token = request.PushToken?.Trim();
        var errors = new Dictionary<string, string[]>();

        if (platform is not ("android" or "ios"))
        {
            errors["platform"] = ["Platform must be 'android' or 'ios'."];
        }

        if (string.IsNullOrWhiteSpace(token) || token.Length > 512)
        {
            errors["pushToken"] = ["Push token is required and must be at most 512 characters."];
        }

        if (errors.Count > 0)
        {
            return Result.Failure(AppError.Validation(errors));
        }

        var user = await userSync.EnsureUserAsync(caller, ct);
        var now = clock.GetUtcNow();

        // The lock keeps parallel registrations from going past the device limit together.
        await limitLock.RunAsync(user.Id, async () =>
        {
            var device = await users.GetDeviceByInstallationIdAsync(installationId, ct);
            if (device is null)
            {
                device = new Device
                {
                    InstallationId = installationId,
                    UserId = user.Id,
                    Platform = platform!,
                    PushToken = token!,
                    LastSeenAtUtc = now
                };
                await users.AddDeviceAsync(device, ct);
            }
            else
            {
                device.UserId = user.Id;
                device.Platform = platform!;
                device.PushToken = token!;
                device.LastSeenAtUtc = now;
            }

            await users.SaveChangesAsync(ct);
            await users.TrimDevicesAsync(device, FreePlanLimits.MaxDevicesPerUser, ct);
            return Result<bool>.Success(true);
        }, ct);

        return Result.Success();
    }
}

public sealed class UnregisterDeviceHandler(
    UserSyncService userSync,
    IUserRepository users)
{
    public async Task HandleAsync(CallerIdentity caller, Guid installationId, CancellationToken ct)
    {
        var user = await userSync.EnsureUserAsync(caller, ct);
        var existing = await users.GetDeviceByInstallationIdAsync(installationId, ct);
        if (existing is null || existing.UserId != user.Id)
        {
            return;
        }

        users.RemoveDevice(existing);
        await users.SaveChangesAsync(ct);
    }
}

/// <summary>The unsubscribe link in alert emails (ADR 0009). Anonymous: the token is the credential.</summary>
public sealed class UnsubscribeEmailAlertsHandler(
    IEmailUnsubscribeTokens tokens,
    IUserRepository users)
{
    /// <summary>False when the token is missing or invalid. A token whose user is gone still succeeds.</summary>
    public async Task<bool> HandleAsync(string? token, CancellationToken ct)
    {
        if (!tokens.TryRead(token, out var userId))
        {
            return false;
        }

        await users.DisableEmailAlertsAsync(userId, ct);
        return true;
    }
}

public sealed class DeleteMeHandler(
    IUserRepository users,
    ITeamRepository teams,
    IIdentityDeletionQueue identityDeletions,
    TimeProvider clock)
{
    public async Task HandleAsync(CallerIdentity caller, CancellationToken ct)
    {
        // The Entra user goes too (ADR 0011), even without a profile here: it may predate this rule.
        identityDeletions.Enqueue(caller.EntraOid, clock.GetUtcNow());

        var user = await users.GetByEntraOidAsync(caller.EntraOid, ct);
        if (user is null)
        {
            await users.SaveChangesAsync(ct);
            return;
        }

        var userTeams = await teams.GetTeamsWithMembersForUserAsync(user.Id, ct);
        foreach (var team in userTeams)
        {
            if (team.Members.Count <= 1)
            {
                await teams.UnassignProjectMonitorsForTeamAsync(team.Id, ct);
                teams.RemoveTeam(team);
                continue;
            }

            var self = team.Members.FirstOrDefault(m => m.UserId == user.Id);
            if (self is not null
                && self.Role == TeamRole.Admin
                && team.Members.Count(m => m.Role == TeamRole.Admin) <= 1)
            {
                var successor = team.Members
                    .Where(m => m.UserId != user.Id)
                    .OrderBy(m => m.JoinedAtUtc)
                    .ThenBy(m => m.UserId)
                    .First();
                successor.Role = TeamRole.Admin;
            }
        }

        var sentInvitations = await teams.GetInvitationsSentByUserAsync(user.Id, ct);
        foreach (var invitation in sentInvitations)
        {
            teams.RemoveInvitation(invitation);
        }

        users.RemoveUser(user);
        await users.SaveChangesAsync(ct);
    }
}
