using System.Net;
using Yuzuy.Domain.Monitors;

namespace Yuzuy.Application.Alerts.Email;

/// <summary>
/// Builds the alert email in the recipient's language (ADR 0010). It uses the same title and text as the push notification and, on purpose, never
/// the monitor URL, headers or response bodies: they can carry secrets (ADR 0009).
/// </summary>
public sealed class EmailAlertComposer(EmailOptions settings, IEmailUnsubscribeTokens tokens)
{
    public OutgoingEmail Compose(ClaimedEmail email)
    {
        var webBase = settings.WebAppBaseUrl.TrimEnd('/');
        var apiBase = settings.ApiBaseUrl.TrimEnd('/');

        var texts = AlertTexts.For(email.RecipientLanguage);
        var push = AlertDispatcher.BuildMessage(ToAlertEvent(email), email.RecipientLanguage);
        var token = Uri.EscapeDataString(tokens.Create(email.UserId));
        var viewUrl = email.IncidentId is { } incidentId && email.AlertType != "ssl_expiring"
            ? $"{webBase}/incidents/{incidentId}?teamId={email.TeamId}"
            : $"{webBase}/monitors/{email.MonitorId}?teamId={email.TeamId}";
        var unsubscribePageUrl = $"{webBase}/baja?token={token}";
        var oneClickUrl = $"{apiBase}/api/email/unsubscribe?token={token}";
        var when = FormatLocalTime(email.OccurredAtUtc, email.RecipientTimeZone, texts);

        var text = $"""
            {push.Body}

            {texts.MonitorLabel}: {email.MonitorName}
            {texts.DateLabel}: {when}

            {texts.ViewInYuzuy}: {viewUrl}

            --
            {texts.WhyYouGetThis}
            {texts.Unsubscribe}: {unsubscribePageUrl}
            """;

        var html = $"""
            <!doctype html>
            <html lang="{texts.HtmlLang}">
            <body style="margin:0;padding:24px;background:#f6f6f4;font-family:Arial,Helvetica,sans-serif;color:#1c1c1a;">
              <div style="max-width:560px;margin:0 auto;background:#ffffff;border:1px solid #e4e4df;border-radius:12px;padding:24px;">
                <h1 style="font-size:18px;margin:0 0 12px;">{Encode(push.Title)}</h1>
                <p style="font-size:14px;line-height:1.5;margin:0 0 16px;">{Encode(push.Body)}</p>
                <p style="font-size:13px;line-height:1.6;margin:0 0 20px;color:#55554f;">
                  {Encode(texts.MonitorLabel)}: <strong>{Encode(email.MonitorName)}</strong><br>
                  {Encode(texts.DateLabel)}: {Encode(when)}
                </p>
                <a href="{Encode(viewUrl)}" style="display:inline-block;background:#1c1c1a;color:#ffffff;text-decoration:none;font-size:14px;padding:10px 16px;border-radius:8px;">{Encode(texts.ViewInYuzuy)}</a>
              </div>
              <p style="max-width:560px;margin:16px auto 0;font-size:12px;line-height:1.5;color:#77776f;text-align:center;">
                {Encode(texts.WhyYouGetThis)}<br>
                <a href="{Encode(unsubscribePageUrl)}" style="color:#77776f;">{Encode(texts.Unsubscribe)}</a>
              </p>
            </body>
            </html>
            """;

        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["List-Unsubscribe"] = $"<{oneClickUrl}>",
            ["List-Unsubscribe-Post"] = "List-Unsubscribe=One-Click"
        };

        return new OutgoingEmail(email.RecipientEmail!, push.Title, text, html, headers);
    }

    private static AlertEvent ToAlertEvent(ClaimedEmail email) => new(
        email.AlertType switch
        {
            "incident_opened" => AlertEventType.IncidentOpened,
            "incident_escalated" => AlertEventType.IncidentEscalated,
            "incident_resolved" => AlertEventType.IncidentResolved,
            "ssl_expiring" => AlertEventType.SslExpiring,
            _ => throw new ArgumentOutOfRangeException(nameof(email), email.AlertType, "Unknown alert type.")
        },
        email.TeamId,
        email.MonitorId,
        email.MonitorName,
        email.IncidentId,
        Enum.TryParse<MonitorStatus>(email.Severity, out var severity) ? severity : null,
        email.ErrorSummary,
        email.SslDaysRemaining);

    private static string FormatLocalTime(DateTimeOffset utc, string? timeZoneId, AlertTexts texts)
    {
        var zone = !string.IsNullOrWhiteSpace(timeZoneId)
                   && TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out var found)
            ? found
            : TimeZoneInfo.Utc;
        var local = TimeZoneInfo.ConvertTime(utc, zone);
        var zoneLabel = zone == TimeZoneInfo.Utc ? "UTC" : timeZoneId;
        return $"{texts.FormatDate(local)} ({zoneLabel})";
    }

    private static string Encode(string value) => WebUtility.HtmlEncode(value);
}
