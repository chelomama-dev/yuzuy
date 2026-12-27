using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Yuzuy.Application.Alerts;
using Yuzuy.Infrastructure.Notifications;

namespace Yuzuy.UnitTests.Notifications;

public sealed class FcmHttpPushNotificationSenderTests
{
    [Theory]
    [InlineData(HttpStatusCode.OK, "{}", PushSendStatus.Sent)]
    [InlineData(HttpStatusCode.NotFound, """{"error":{"details":[{"errorCode":"UNREGISTERED"}]}}""", PushSendStatus.InvalidToken)]
    // Malformed token
    [InlineData(
        HttpStatusCode.BadRequest,
        """{"error":{"status":"INVALID_ARGUMENT","details":[{"errorCode":"INVALID_ARGUMENT"},{"fieldViolations":[{"field":"message.token"}]}]}}""",
        PushSendStatus.InvalidToken)]
    // Something wrong with our own payload or project must not delete devices
    [InlineData(
        HttpStatusCode.BadRequest,
        """{"error":{"status":"INVALID_ARGUMENT","details":[{"fieldViolations":[{"field":"message.data"}]}]}}""",
        PushSendStatus.Failed)]
    [InlineData(HttpStatusCode.Forbidden, """{"error":{"details":[{"errorCode":"SENDER_ID_MISMATCH"}]}}""", PushSendStatus.Failed)]
    public async Task SendAsync_MapsTheFcmResponse(HttpStatusCode statusCode, string body, PushSendStatus expected)
    {
        var options = new FcmOptions("project", "access-token");
        using var http = new HttpClient(new StubHandler(statusCode, body));
        var sender = new FcmHttpPushNotificationSender(
            http, options, new StaticFcmAccessTokenProvider(options), NullLogger<FcmHttpPushNotificationSender>.Instance);

        var status = await sender.SendAsync(
            "token", "android", new PushNotificationMessage("Title", "Body", new Dictionary<string, string>()), CancellationToken.None);

        Assert.Equal(expected, status);
    }

    private sealed class StubHandler(HttpStatusCode statusCode, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(statusCode) { Content = new StringContent(body) });
    }
}
