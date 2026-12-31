using System.Text.RegularExpressions;
using Yuzuy.Domain.Notifications;

namespace Yuzuy.Application.Alerts.Channels;

/// <summary>Accepts only what each kind of channel really looks like, so a wrong paste fails when it is created.</summary>
public static partial class ChannelUrl
{
    public const int MaxLength = 2048;

    /// <summary>The longest name DNS allows. <see cref="Uri"/> accepts longer ones.</summary>
    private const int MaxHostLength = 253;

    public static Uri? Parse(AlertChannelKind kind, string? text)
    {
        if (text is null
            || text.Trim() is not { Length: <= MaxLength } trimmed
            || !Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || uri.Host.Length is 0 or > MaxHostLength
            || uri.UserInfo.Length > 0)
        {
            return null;
        }

        return kind switch
        {
            AlertChannelKind.Discord => IsDiscord(uri) ? uri : null,
            AlertChannelKind.Slack => uri.IsDefaultPort && uri.Host == "hooks.slack.com" && SlackPath().IsMatch(uri.AbsolutePath) ? uri : null,
            _ => uri
        };
    }

    private static bool IsDiscord(Uri uri) =>
        uri.IsDefaultPort
        && uri.Host is "discord.com" or "discordapp.com" or "canary.discord.com" or "ptb.discord.com"
        && DiscordPath().IsMatch(uri.AbsolutePath)
        // A forum or thread is chosen in the query; anything else there would change how we talk to Discord.
        && (uri.Query.Length == 0 || ThreadQuery().IsMatch(uri.Query));

    [GeneratedRegex(@"^/api(/v\d{1,2})?/webhooks/\d{1,20}/[A-Za-z0-9_-]+\z")]
    private static partial Regex DiscordPath();

    [GeneratedRegex(@"^\?thread_id=\d{1,20}\z")]
    private static partial Regex ThreadQuery();

    [GeneratedRegex(@"^/services/[A-Za-z0-9]+/[A-Za-z0-9]+/[A-Za-z0-9]+\z")]
    private static partial Regex SlackPath();
}
