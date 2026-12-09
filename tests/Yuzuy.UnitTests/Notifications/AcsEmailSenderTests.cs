using Azure;
using Azure.Communication.Email;
using Microsoft.Extensions.Logging.Abstractions;
using Yuzuy.Application.Alerts.Email;
using Yuzuy.Infrastructure.Notifications;
using EmailSendResult = Yuzuy.Application.Alerts.Email.EmailSendResult;
using EmailSendStatus = Yuzuy.Application.Alerts.Email.EmailSendStatus;

namespace Yuzuy.UnitTests.Notifications;

public sealed class AcsEmailSenderTests
{
    private static readonly OutgoingEmail Email = new(
        "ada@example.com",
        "Monitor caído: API",
        "texto",
        "<p>html</p>",
        new Dictionary<string, string>
        {
            ["List-Unsubscribe"] = "<https://api.example.com/api/email/unsubscribe?token=t>",
            ["List-Unsubscribe-Post"] = "List-Unsubscribe=One-Click"
        });

    [Fact]
    public async Task Send_PassesSenderHeadersAndNoTracking_AndReportsSent()
    {
        var client = new FakeEmailClient(null);
        var result = await Sender(client).SendAsync(Email, CancellationToken.None);

        Assert.Equal(EmailSendResult.Sent, result);
        Assert.Equal(WaitUntil.Started, client.Wait);
        var message = client.Message!;
        Assert.Equal("alertas@getyuzuy.com", message.SenderAddress);
        Assert.Equal("ada@example.com", Assert.Single(message.Recipients.To).Address);
        Assert.True(message.UserEngagementTrackingDisabled);
        Assert.Equal("List-Unsubscribe=One-Click", message.Headers["List-Unsubscribe-Post"]);
        Assert.StartsWith("<https://api.example.com/", message.Headers["List-Unsubscribe"]);
    }

    [Theory]
    [InlineData(429, EmailSendStatus.RateLimited)]
    [InlineData(400, EmailSendStatus.Rejected)]
    [InlineData(422, EmailSendStatus.Rejected)]
    [InlineData(500, EmailSendStatus.Failed)]
    [InlineData(503, EmailSendStatus.Failed)]
    public async Task Send_MapsAcsErrors(int status, EmailSendStatus expected)
    {
        var client = new FakeEmailClient(new RequestFailedException(status, "boom"));
        var result = await Sender(client).SendAsync(Email, CancellationToken.None);

        Assert.Equal(expected, result.Status);
        if (expected == EmailSendStatus.RateLimited)
        {
            // No Retry-After header: wait a minute.
            Assert.Equal(TimeSpan.FromMinutes(1), result.RetryAfter);
        }
    }

    private static AcsEmailSender Sender(EmailClient client) =>
        new(client, new EmailOptions(), NullLogger<AcsEmailSender>.Instance);

    private sealed class FakeEmailClient(Exception? toThrow) : EmailClient
    {
        public WaitUntil? Wait { get; private set; }
        public EmailMessage? Message { get; private set; }

        public override Task<EmailSendOperation> SendAsync(
            WaitUntil wait,
            EmailMessage message,
            CancellationToken cancellationToken = default)
        {
            Wait = wait;
            Message = message;
            return toThrow is null
                ? Task.FromResult<EmailSendOperation>(null!)
                : Task.FromException<EmailSendOperation>(toThrow);
        }
    }
}
