using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Yuzuy.Application.Alerts.Email;
using Yuzuy.Application.Common;
using Yuzuy.Domain.Monitors;
using Yuzuy.Domain.Notifications;

namespace Yuzuy.Application.Alerts.Channels;

/// <summary>
/// Builds the request for each kind of channel, with the same text as the push notification. Like the emails, it never
/// carries the monitor's URL, headers or response bodies.
/// </summary>
public sealed class ChannelComposer(ISecretProtector protector, EmailOptions urls, TimeProvider clock)
{
    private const int Red = 0xE5484D;
    private const int Amber = 0xF5A524;
    private const int Green = 0x30A46C;
    private const int Yuzu = 0xD9E021;

    /// <summary>Discord allows 4096 characters and escaping can double these.</summary>
    private const int MaxDiscordBody = 1500;

    /// <summary>Already escaped. Slack rejects the message over 3000, link included.</summary>
    private const int MaxSlackBody = 2500;

    // Readable accents and quotes; this JSON never goes inside HTML.
    private static readonly JsonSerializerOptions Json = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>Null when the stored URL or secret can't be decrypted.</summary>
    public ChannelRequest? Compose(AlertChannel channel, ChannelOutboxMessage message)
    {
        var alert = new AlertEvent(
            AlertEvent.ParseTypeKey(message.AlertType),
            channel.TeamId,
            message.MonitorId,
            message.MonitorName,
            message.IncidentId,
            Enum.TryParse<MonitorStatus>(message.Severity, out var severity) ? severity : null,
            message.ErrorSummary,
            message.SslDaysRemaining);
        var (title, body) = AlertTexts.For(channel.Language).Push(alert);
        var color = alert.Type switch
        {
            AlertEventType.IncidentResolved => Green,
            AlertEventType.SslExpiring => Amber,
            _ => alert.Severity == MonitorStatus.Degraded ? Amber : Red
        };

        return Build(channel, new Content(
            message.Id,
            alert.TypeKey,
            title,
            body,
            AlertLinks.View(urls.WebAppBaseUrl, channel.TeamId, message.MonitorId, message.IncidentId),
            color,
            message.OccurredAtUtc,
            new JsonObject { ["id"] = message.MonitorId, ["name"] = message.MonitorName },
            message.IncidentId is { } incidentId
                ? new JsonObject
                {
                    ["id"] = incidentId,
                    ["severity"] = alert.Severity is { } s ? JsonNamingPolicy.CamelCase.ConvertName(s.ToString()) : null,
                    ["errorSummary"] = message.ErrorSummary
                }
                : null,
            message.SslDaysRemaining));
    }

    /// <inheritdoc cref="Compose"/>
    public ChannelRequest? ComposeTest(AlertChannel channel)
    {
        var (title, body) = AlertTexts.For(channel.Language).ChannelTest;
        return Build(channel, new Content(
            Guid.NewGuid(), "test", title, body, urls.WebAppBaseUrl, Yuzu, clock.GetUtcNow(), null, null, null));
    }

    private ChannelRequest? Build(AlertChannel channel, Content content)
    {
        if (!protector.TryUnprotect(channel.EncryptedUrl, out var url))
        {
            return null;
        }

        var viewText = AlertTexts.For(channel.Language).ViewInYuzuy;
        IReadOnlyDictionary<string, string> headers = new Dictionary<string, string>();
        string json;
        switch (channel.Kind)
        {
            case AlertChannelKind.Discord:
                json = Discord(content, viewText).ToJsonString(Json);
                break;
            case AlertChannelKind.Slack:
                json = Slack(content, viewText).ToJsonString(Json);
                break;
            default:
                if (channel.EncryptedSigningSecret is null
                    || !protector.TryUnprotect(channel.EncryptedSigningSecret, out var secret))
                {
                    return null;
                }

                json = Webhook(content, channel.TeamId).ToJsonString(Json);
                headers = WebhookSignature.Headers(secret, content.Id, clock.GetUtcNow(), json);
                break;
        }

        return new ChannelRequest(channel.Kind, new Uri(url), json, headers);
    }

    private static JsonObject Discord(Content content, string viewText) => new()
    {
        ["username"] = "Yuzuy",
        // Names and errors come from other people and servers: they must not ping @everyone.
        ["allowed_mentions"] = new JsonObject { ["parse"] = new JsonArray() },
        ["embeds"] = new JsonArray(new JsonObject
        {
            ["title"] = Truncate(EscapeMarkdown(content.Title), 256),
            ["description"] = $"{EscapeMarkdown(Truncate(content.Body, MaxDiscordBody))}\n\n[{viewText}]({content.ViewUrl})",
            ["color"] = content.Color,
            ["timestamp"] = content.OccurredAtUtc.UtcDateTime.ToString("O")
        })
    };

    private static JsonObject Slack(Content content, string viewText)
    {
        var title = EscapeSlack(content.Title, MaxSlackBody);
        var body = EscapeSlack(content.Body, MaxSlackBody);
        return new JsonObject
        {
            // What notifications and screen readers use.
            ["text"] = title,
            ["attachments"] = new JsonArray(new JsonObject
            {
                ["color"] = $"#{content.Color:X6}",
                ["blocks"] = new JsonArray(new JsonObject
                {
                    ["type"] = "section",
                    ["text"] = new JsonObject { ["type"] = "mrkdwn", ["text"] = $"{body}\n<{content.ViewUrl}|{viewText}>" }
                })
            })
        };
    }

    /// <summary>A contract with whoever receives it: add fields, never rename or remove them.</summary>
    private static JsonObject Webhook(Content content, Guid teamId) => new()
    {
        ["id"] = content.Id,
        ["type"] = content.Type,
        ["occurredAt"] = content.OccurredAtUtc,
        ["title"] = content.Title,
        ["message"] = content.Body,
        ["url"] = content.ViewUrl,
        ["teamId"] = teamId,
        ["monitor"] = content.Monitor,
        ["incident"] = content.Incident,
        ["sslDaysRemaining"] = content.SslDaysRemaining
    };

    private static string EscapeMarkdown(string text)
    {
        var escaped = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            if (c is '\\' or '*' or '_' or '~' or '`' or '|' or '>' or '<' or '[' or ']' or '(' or ')' or '#')
            {
                escaped.Append('\\');
            }

            escaped.Append(c);
        }

        return escaped.ToString();
    }

    /// <summary>The three characters Slack asks to escape; without them there are no links or mentions.</summary>
    private static string EscapeSlack(string text, int max)
    {
        var escaped = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            var next = c switch { '&' => "&amp;", '<' => "&lt;", '>' => "&gt;", _ => c.ToString() };
            if (escaped.Length + next.Length >= max)
            {
                return escaped.Append('…').ToString();
            }

            escaped.Append(next);
        }

        return escaped.ToString();
    }

    private static string Truncate(string text, int max) => text.Length <= max ? text : string.Concat(text.AsSpan(0, max - 1), "…");

    private sealed record Content(
        Guid Id,
        string Type,
        string Title,
        string Body,
        string ViewUrl,
        int Color,
        DateTimeOffset OccurredAtUtc,
        JsonObject? Monitor,
        JsonObject? Incident,
        int? SslDaysRemaining);
}
