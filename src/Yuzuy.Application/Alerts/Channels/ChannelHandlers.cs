using Yuzuy.Application.Common;
using Yuzuy.Application.Me;
using Yuzuy.Application.Monitors;
using Yuzuy.Domain.Notifications;
using Yuzuy.Domain.Users;

namespace Yuzuy.Application.Alerts.Channels;

// A plain class on purpose: a record's generated ToString would print the URL, which is a credential.
public sealed class CreateAlertChannelRequest
{
    public string? Kind { get; init; }

    public string? Name { get; init; }

    public string? Url { get; init; }

    public string? Language { get; init; }
}

public sealed record AlertChannelResponse(
    Guid ChannelId,
    string Kind,
    string Name,
    string Host,
    string Language,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastSentAt,
    string? LastError,
    bool IsDisabled);

public sealed record AlertChannelListResponse(IReadOnlyList<AlertChannelResponse> Channels);

/// <summary>The only response that carries the signing secret; null except for generic webhooks.</summary>
public sealed record CreatedAlertChannelResponse(AlertChannelResponse Channel, string? SigningSecret)
{
    public override string ToString() => $"CreatedAlertChannelResponse {{ ChannelId = {Channel.ChannelId} }}";
}

public sealed record AlertChannelTestResponse(bool Delivered, string? Error);

internal static class ChannelRules
{
    public static AppError NotFound(Guid channelId) => AppError.NotFound($"Alert channel {channelId} was not found.");

    public static AlertChannelResponse ToResponse(AlertChannel c) => new(
        c.Id,
        MonitorEnums.ToApi(c.Kind),
        c.Name,
        c.Host,
        c.Language,
        c.CreatedAtUtc,
        c.LastSentAtUtc,
        c.LastError,
        c.DisabledAtUtc is not null);
}

public sealed class ListAlertChannelsHandler(IAlertChannelRepository channels)
{
    public async Task<AlertChannelListResponse> HandleAsync(Guid teamId, CancellationToken ct) =>
        new((await channels.ListAsync(teamId, ct)).Select(ChannelRules.ToResponse).ToList());
}

public sealed class CreateAlertChannelHandler(
    UserSyncService userSync,
    ITeamRepository teams,
    IAlertChannelRepository channels,
    ISecretProtector protector,
    ILimitLock limitLock,
    TimeProvider clock)
{
    public async Task<Result<CreatedAlertChannelResponse>> HandleAsync(
        CallerIdentity caller, Guid teamId, CreateAlertChannelRequest request, CancellationToken ct)
    {
        var user = await userSync.EnsureUserAsync(caller, ct);
        if (!await teams.IsAdminAsync(teamId, user.Id, ct))
        {
            return Result<CreatedAlertChannelResponse>.Failure(AppError.Forbidden());
        }

        var errors = new Dictionary<string, string[]>();
        var name = request.Name?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 80)
        {
            errors["name"] = ["Channel name must be between 1 and 80 characters."];
        }

        if (request.Language is not (UserLanguages.English or UserLanguages.Spanish))
        {
            errors["language"] = ["Language must be 'en' or 'es'."];
        }

        Uri? url = null;
        if (!MonitorEnums.TryParse<AlertChannelKind>(request.Kind, out var kind))
        {
            errors["kind"] = ["Kind must be 'discord', 'slack' or 'webhook'."];
        }
        else if ((url = ChannelUrl.Parse(kind, request.Url)) is null)
        {
            errors["url"] = [kind switch
            {
                AlertChannelKind.Discord => "Must be a Discord webhook URL (https://discord.com/api/webhooks/...).",
                AlertChannelKind.Slack => "Must be a Slack incoming webhook URL (https://hooks.slack.com/services/...).",
                _ => $"Must be an absolute https:// URL without credentials, of at most {ChannelUrl.MaxLength} characters."
            }];
        }

        if (errors.Count > 0)
        {
            return Result<CreatedAlertChannelResponse>.Failure(AppError.Validation(errors));
        }

        var secret = kind == AlertChannelKind.Webhook ? WebhookSignature.CreateSecret() : null;
        // Before the lock: encrypting may call Key Vault.
        var channel = new AlertChannel
        {
            TeamId = teamId,
            Kind = kind,
            Name = name!,
            EncryptedUrl = protector.Protect(url!.AbsoluteUri),
            Host = url.Host,
            EncryptedSigningSecret = secret is null ? null : protector.Protect(secret),
            Language = request.Language!,
            CreatedAtUtc = clock.GetUtcNow()
        };

        return await limitLock.RunAsync(teamId, async () =>
        {
            if (await channels.CountAsync(teamId, ct) >= FreePlanLimits.MaxAlertChannelsPerTeam)
            {
                return Result<CreatedAlertChannelResponse>.Failure(
                    AppError.Conflict(UserMessages.AlertChannelLimit(FreePlanLimits.MaxAlertChannelsPerTeam)));
            }

            await channels.AddAsync(channel, ct);
            return Result<CreatedAlertChannelResponse>.Success(
                new CreatedAlertChannelResponse(ChannelRules.ToResponse(channel), secret));
        }, ct);
    }
}

public sealed class DeleteAlertChannelHandler(
    UserSyncService userSync, ITeamRepository teams, IAlertChannelRepository channels)
{
    public async Task<Result> HandleAsync(CallerIdentity caller, Guid teamId, Guid channelId, CancellationToken ct)
    {
        var user = await userSync.EnsureUserAsync(caller, ct);
        if (!await teams.IsAdminAsync(teamId, user.Id, ct))
        {
            return Result.Failure(AppError.Forbidden());
        }

        return await channels.DeleteAsync(teamId, channelId, ct)
            ? Result.Success()
            : Result.Failure(ChannelRules.NotFound(channelId));
    }
}

/// <summary>Sends a test message right away, so whoever sets the channel up sees whether it works.</summary>
public sealed class TestAlertChannelHandler(
    UserSyncService userSync,
    ITeamRepository teams,
    IUserRepository users,
    IAlertChannelRepository channels,
    ChannelComposer composer,
    IChannelSender sender,
    TimeProvider clock)
{
    public async Task<Result<AlertChannelTestResponse>> HandleAsync(
        CallerIdentity caller, Guid teamId, Guid channelId, CancellationToken ct)
    {
        var user = await userSync.EnsureUserAsync(caller, ct);
        if (!await teams.IsAdminAsync(teamId, user.Id, ct))
        {
            return Result<AlertChannelTestResponse>.Failure(AppError.Forbidden());
        }

        if (await channels.GetAsync(teamId, channelId, ct) is not { } channel)
        {
            return Result<AlertChannelTestResponse>.Failure(ChannelRules.NotFound(channelId));
        }

        // Per user, not per channel: deleting and creating channels must not give more.
        var todayUtc = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        if (!await users.TryUseChannelTestAsync(user.Id, todayUtc, FreePlanLimits.MaxChannelTestsPerUserPerDay, ct))
        {
            return Result<AlertChannelTestResponse>.Failure(
                AppError.TooManyRequests(UserMessages.ChannelTestDailyLimit(FreePlanLimits.MaxChannelTestsPerUserPerDay)));
        }

        var result = composer.ComposeTest(channel) is { } request
            ? await sender.SendAsync(request, ct)
            : new ChannelSendResult(ChannelSendStatus.Failed, ChannelErrors.Unreadable);
        if (result.Status == ChannelSendStatus.Sent)
        {
            await channels.SetSentAsync(channel.Id, clock.GetUtcNow(), CancellationToken.None);
        }
        else
        {
            await channels.SetErrorAsync(channel.Id, result.Error ?? ChannelErrors.Connection, CancellationToken.None);
        }

        return Result<AlertChannelTestResponse>.Success(
            new AlertChannelTestResponse(result.Status == ChannelSendStatus.Sent, result.Error));
    }
}
