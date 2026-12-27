using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Yuzuy.Application.Alerts;

namespace Yuzuy.Infrastructure.Notifications;

public sealed record FcmOptions(string ProjectId, string? AccessToken = null);

public interface IFcmAccessTokenProvider
{
    Task<string?> GetAccessTokenAsync(CancellationToken ct);
}

public sealed class StaticFcmAccessTokenProvider(FcmOptions options) : IFcmAccessTokenProvider
{
    public Task<string?> GetAccessTokenAsync(CancellationToken ct) =>
        Task.FromResult(options.AccessToken);
}

/// <summary>
/// Sends push notifications via the Firebase Cloud Messaging HTTP v1 API without requiring external SDK packages.
/// Credentials are supplied via configuration/Key Vault or an <see cref="IFcmAccessTokenProvider"/> implementation.
/// </summary>
public sealed class FcmHttpPushNotificationSender(
    HttpClient httpClient,
    FcmOptions options,
    IFcmAccessTokenProvider tokenProvider,
    ILogger<FcmHttpPushNotificationSender> logger) : IPushNotificationSender
{
    private readonly Uri _endpoint = new($"https://fcm.googleapis.com/v1/projects/{options.ProjectId}/messages:send");

    public async Task<PushSendStatus> SendAsync(
        string pushToken,
        string platform,
        PushNotificationMessage message,
        CancellationToken ct)
    {
        var accessToken = await tokenProvider.GetAccessTokenAsync(ct);
        if (string.IsNullOrWhiteSpace(accessToken))
        {
            logger.LogWarning("FCM access token is not available; skipping push delivery.");
            return PushSendStatus.Failed;
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, _endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Content = JsonContent.Create(new
        {
            message = new
            {
                token = pushToken,
                notification = new
                {
                    title = message.Title,
                    body = message.Body
                },
                data = message.Data
            }
        });

        using var response = await httpClient.SendAsync(request, ct);
        if (response.IsSuccessStatusCode)
        {
            return PushSendStatus.Sent;
        }

        var responseBody = await response.Content.ReadAsStringAsync(ct);
        if (IsInvalidTokenResponse(response.StatusCode, responseBody))
        {
            return PushSendStatus.InvalidToken;
        }

        logger.LogWarning("FCM delivery failed with HTTP {StatusCode}.", (int)response.StatusCode);
        return PushSendStatus.Failed;
    }

    internal static bool IsInvalidTokenResponse(HttpStatusCode statusCode, string responseBody)
    {
        if (statusCode is not (HttpStatusCode.NotFound or HttpStatusCode.BadRequest)
            || string.IsNullOrWhiteSpace(responseBody))
        {
            return false;
        }

        try
        {
            using var doc = JsonDocument.Parse(responseBody);
            if (!doc.RootElement.TryGetProperty("error", out var error))
            {
                return false;
            }

            if (error.TryGetProperty("details", out var details) && details.ValueKind == JsonValueKind.Array)
            {
                foreach (var detail in details.EnumerateArray())
                {
                    if (IsInvalidTokenField(detail))
                    {
                        return true;
                    }

                    if (detail.TryGetProperty("errorCode", out var code)
                        && code.ValueKind == JsonValueKind.String
                        && string.Equals(code.GetString(), "UNREGISTERED", StringComparison.Ordinal))
                    {
                        return true;
                    }
                }
            }

            if (error.TryGetProperty("status", out var status)
                && status.ValueKind == JsonValueKind.String
                && string.Equals(status.GetString(), "UNREGISTERED", StringComparison.Ordinal))
            {
                return true;
            }
        }
        catch (JsonException)
        {
            // Ignore malformed error body.
        }

        return false;
    }

    /// <summary>
    /// A malformed token is a generic INVALID_ARGUMENT that names the field. Without the field it could be our payload,
    /// and good devices must not be deleted for that.
    /// </summary>
    private static bool IsInvalidTokenField(JsonElement detail) =>
        detail.TryGetProperty("fieldViolations", out var violations)
        && violations.ValueKind == JsonValueKind.Array
        && violations.EnumerateArray().Any(v =>
            v.TryGetProperty("field", out var field)
            && field.ValueKind == JsonValueKind.String
            && string.Equals(field.GetString(), "message.token", StringComparison.Ordinal));
}
