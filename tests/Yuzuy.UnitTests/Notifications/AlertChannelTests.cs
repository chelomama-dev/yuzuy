using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Yuzuy.Application.Alerts.Channels;
using Yuzuy.Application.Alerts.Email;
using Yuzuy.Application.Common;
using Yuzuy.Domain.Notifications;
using Yuzuy.Infrastructure.Checks;
using Yuzuy.Infrastructure.Notifications;

namespace Yuzuy.UnitTests.Notifications;

public sealed class AlertChannelTests
{
    private static readonly Guid TeamId = Guid.NewGuid();

    [Theory]
    [InlineData("discord", "https://discord.com/api/webhooks/123/abc-DEF_1", true)]
    [InlineData("discord", " https://ptb.discord.com/api/v10/webhooks/123/abc?thread_id=99 ", true)]
    [InlineData("discord", "https://discord.com/api/webhooks/123/abc?wait=true", false)]
    [InlineData("discord", "http://discord.com/api/webhooks/123/abc", false)]
    [InlineData("discord", "https://discord.com:8443/api/webhooks/123/abc", false)]
    [InlineData("discord", "https://discord.com.evil.example/api/webhooks/123/abc", false)]
    [InlineData("discord", "https://discord.com/channels/123/456", false)]
    [InlineData("slack", "https://hooks.slack.com/services/T0/B0/xyz", true)]
    [InlineData("slack", "https://hooks.slack.com/workflows/T0/B0/xyz", false)]
    [InlineData("slack", "https://example.com/services/T0/B0/xyz", false)]
    [InlineData("webhook", "https://example.com:8443/hook?key=1", true)]
    [InlineData("webhook", "http://example.com/hook", false)]
    [InlineData("webhook", "https://user:pass@example.com/hook", false)]
    [InlineData("webhook", "/hook", false)]
    [InlineData("webhook", null, false)]
    public void ChannelUrl_AcceptsOnlyWhatEachKindUses(string kind, string? url, bool valid) =>
        Assert.Equal(valid, ChannelUrl.Parse(Enum.Parse<AlertChannelKind>(kind, ignoreCase: true), url) is not null);

    [Fact]
    public void Discord_CantPingAnyoneOrBreakTheFormat()
    {
        var request = Composer().Compose(Channel(AlertChannelKind.Discord), Alert("@everyone **[x](https://evil.example)**"))!;

        using var json = JsonDocument.Parse(request.JsonBody);
        Assert.Empty(json.RootElement.GetProperty("allowed_mentions").GetProperty("parse").EnumerateArray());
        var embed = json.RootElement.GetProperty("embeds")[0];
        Assert.DoesNotContain("[x](", embed.GetProperty("title").GetString());
        Assert.Contains($"teamId={TeamId}", embed.GetProperty("description").GetString());
        Assert.Empty(request.Headers);
    }

    [Fact]
    public void Slack_EscapesMentionsAndLinks()
    {
        var request = Composer().Compose(Channel(AlertChannelKind.Slack), Alert("<!channel> & co"))!;

        Assert.DoesNotContain("<!channel>", request.JsonBody);
        Assert.Contains("&lt;!channel&gt; &amp; co", request.JsonBody);
    }

    [Fact]
    public void Slack_StaysUnderItsLimit_HoweverMuchIsEscaped()
    {
        var request = Composer().Compose(Channel(AlertChannelKind.Slack), Alert("Pagos", new string('&', 1024)))!;

        using var json = JsonDocument.Parse(request.JsonBody);
        var text = json.RootElement.GetProperty("attachments")[0].GetProperty("blocks")[0].GetProperty("text").GetProperty("text").GetString()!;
        Assert.InRange(text.Length, 2400, 3000);
        Assert.Contains("&amp;…", text);
    }

    [Fact]
    public void ChannelUrl_RejectsHostsLongerThanDnsAllows() =>
        Assert.Null(ChannelUrl.Parse(
            AlertChannelKind.Webhook, $"https://{string.Join('.', Enumerable.Repeat(new string('a', 60), 6))}/hook"));

    [Fact]
    public void Webhook_IsSignedAsStandardWebhooks_WithTheSameIdOnRetries()
    {
        var secret = WebhookSignature.CreateSecret();
        var alert = Alert("Pagos");
        var channel = Channel(AlertChannelKind.Webhook, secret);

        var request = Composer().Compose(channel, alert)!;

        Assert.Equal(alert.Id.ToString(), request.Headers["webhook-id"]);
        Assert.Equal(alert.Id.ToString(), Composer().Compose(channel, alert)!.Headers["webhook-id"]);
        var signed = $"{alert.Id}.{request.Headers["webhook-timestamp"]}.{request.JsonBody}";
        var key = Convert.FromBase64String(secret["whsec_".Length..]);
        Assert.Equal(
            "v1," + Convert.ToBase64String(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(signed))),
            request.Headers["webhook-signature"]);

        using var json = JsonDocument.Parse(request.JsonBody);
        Assert.Equal("incident_opened", json.RootElement.GetProperty("type").GetString());
        Assert.Equal("Pagos", json.RootElement.GetProperty("monitor").GetProperty("name").GetString());
        Assert.Equal("down", json.RootElement.GetProperty("incident").GetProperty("severity").GetString());
    }

    /// <summary>Computed with Python's hmac, so a mistake in our own code can't agree with itself.</summary>
    [Fact]
    public void Signature_MatchesAKnownVector()
    {
        var id = Guid.Parse("11111111-2222-3333-4444-555555555555");

        var headers = WebhookSignature.Headers(
            "whsec_MfKQ9r8GKYqrTwjUPD8ILPZIo2LaLaSw", id, DateTimeOffset.FromUnixTimeSeconds(1614265330), "{\"test\": 2432232314}");

        Assert.Equal("1614265330", headers["webhook-timestamp"]);
        Assert.Equal("v1,djW2DIJ2hECUMq1d1K+OwS6JK8LJGcY/EAH6u1neC90=", headers["webhook-signature"]);
    }

    [Theory]
    [InlineData(AlertChannelKind.Discord, 204, ChannelSendStatus.Sent)]
    [InlineData(AlertChannelKind.Discord, 404, ChannelSendStatus.Gone)]
    [InlineData(AlertChannelKind.Discord, 403, ChannelSendStatus.Failed)]
    [InlineData(AlertChannelKind.Slack, 403, ChannelSendStatus.Gone)]
    [InlineData(AlertChannelKind.Webhook, 404, ChannelSendStatus.Failed)]
    [InlineData(AlertChannelKind.Webhook, 410, ChannelSendStatus.Gone)]
    [InlineData(AlertChannelKind.Webhook, 302, ChannelSendStatus.Failed)]
    [InlineData(AlertChannelKind.Webhook, 500, ChannelSendStatus.Failed)]
    public async Task Sender_ClassifiesAnswers(AlertChannelKind kind, int status, ChannelSendStatus expected)
    {
        await using var server = new LoopbackServer(_ =>
            LoopbackServer.Response(status, "a secret of theirs", "Location: http://169.254.169.254/\r\n"));
        using var sender = new HttpChannelSender(new AllowAllPolicy(), TimeProvider.System);

        var result = await sender.SendAsync(Request(kind, server.Url), CancellationToken.None);

        Assert.Equal(expected, result.Status);
        Assert.Equal(expected == ChannelSendStatus.Sent ? null : $"HTTP {status}", result.Error);
        Assert.Contains("webhook-id: 1", Assert.Single(server.Requests));
    }

    [Theory]
    [InlineData("Retry-After: 7\r\n", 7)]
    [InlineData("Retry-After: 0\r\n", 1)]
    [InlineData("Retry-After: 999999\r\n", 3600)]
    [InlineData("", 60)]
    public async Task Sender_HonoursRetryAfterWithinReason(string header, int seconds)
    {
        await using var server = new LoopbackServer(_ => LoopbackServer.Response(429, headers: header));
        using var sender = new HttpChannelSender(new AllowAllPolicy(), TimeProvider.System);

        var result = await sender.SendAsync(Request(AlertChannelKind.Discord, server.Url), CancellationToken.None);

        Assert.Equal(ChannelSendStatus.RateLimited, result.Status);
        Assert.Equal(TimeSpan.FromSeconds(seconds), result.RetryAfter);
    }

    [Theory]
    [InlineData("https://127.0.0.1:9/")]
    [InlineData("https://localhost/")]
    [InlineData("https://169.254.169.254/metadata/instance")]
    [InlineData("https://[::ffff:10.0.0.1]/")]
    public async Task Sender_NeverReachesInternalAddresses(string url)
    {
        using var sender = new HttpChannelSender(new PublicAddressPolicy(), TimeProvider.System);

        var result = await sender.SendAsync(Request(AlertChannelKind.Webhook, url), CancellationToken.None);

        Assert.Equal(ChannelSendStatus.Failed, result.Status);
        Assert.Equal(ChannelErrors.BlockedAddress, result.Error);
    }

    private static ChannelRequest Request(AlertChannelKind kind, string url) =>
        new(kind, new Uri(url), "{}", new Dictionary<string, string> { ["webhook-id"] = "1" });

    private static ChannelComposer Composer() =>
        new(new PlainProtector(), new EmailOptions { WebAppBaseUrl = "https://app.example.com/" }, TimeProvider.System);

    private static AlertChannel Channel(AlertChannelKind kind, string? secret = null) => new()
    {
        TeamId = TeamId,
        Kind = kind,
        Name = "Ops",
        EncryptedUrl = "https://example.com/hook",
        Host = "example.com",
        EncryptedSigningSecret = secret,
        Language = "en"
    };

    private static ChannelOutboxMessage Alert(string monitorName, string error = "HTTP 500") => new()
    {
        MonitorId = Guid.NewGuid(),
        IncidentId = Guid.NewGuid(),
        AlertType = "incident_opened",
        MonitorName = monitorName,
        Severity = "Down",
        ErrorSummary = error,
        OccurredAtUtc = DateTimeOffset.UtcNow
    };

    private sealed class PlainProtector : ISecretProtector
    {
        public string Protect(string plaintext) => plaintext;

        public bool TryUnprotect(string ciphertext, [NotNullWhen(true)] out string? plaintext)
        {
            plaintext = ciphertext;
            return true;
        }
    }

    private sealed class AllowAllPolicy : ICheckAddressPolicy
    {
        public bool IsAllowed(IPAddress address) => true;
    }
}
