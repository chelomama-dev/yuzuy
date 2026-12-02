using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Yuzuy.Infrastructure.Notifications;

public sealed record FirebaseServiceAccount(
    string ProjectId,
    string ClientEmail,
    string PrivateKeyPem,
    string TokenUri)
{
    public const string DefaultTokenUri = "https://oauth2.googleapis.com/token";

    public static FirebaseServiceAccount FromFile(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Firebase service account file not found at '{path}'.", path);
        }

        using var stream = File.OpenRead(path);
        return FromStream(stream);
    }

    public static FirebaseServiceAccount FromJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidOperationException("Firebase service account JSON is empty.");
        }

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        return FromStream(stream);
    }

    public static FirebaseServiceAccount FromStream(Stream stream)
    {
        using var doc = JsonDocument.Parse(stream);
        var root = doc.RootElement;

        var projectId = GetRequiredString(root, "project_id");
        var clientEmail = GetRequiredString(root, "client_email");
        var privateKey = GetRequiredString(root, "private_key");
        var tokenUri = root.TryGetProperty("token_uri", out var uriProp)
            && uriProp.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(uriProp.GetString())
            ? uriProp.GetString()!.Trim()
            : DefaultTokenUri;

        return new FirebaseServiceAccount(projectId, clientEmail, privateKey, tokenUri);
    }

    private static string GetRequiredString(JsonElement root, string property)
    {
        if (!root.TryGetProperty(property, out var prop)
            || prop.ValueKind != JsonValueKind.String
            || string.IsNullOrWhiteSpace(prop.GetString()))
        {
            throw new InvalidOperationException($"Firebase service account JSON is missing required property '{property}'.");
        }

        return prop.GetString()!.Trim();
    }
}

/// <summary>
/// Exchanges a Google service account JSON key for a short-lived OAuth2 Bearer token scoped to FCM HTTP v1,
/// caching the token until 5 minutes before expiry.
/// </summary>
public sealed class ServiceAccountFcmAccessTokenProvider(
    HttpClient httpClient,
    FirebaseServiceAccount serviceAccount,
    TimeProvider timeProvider,
    ILogger<ServiceAccountFcmAccessTokenProvider> logger) : IFcmAccessTokenProvider, IDisposable
{
    private const string FcmScope = "https://www.googleapis.com/auth/firebase.messaging";
    private static readonly TimeSpan RefreshMargin = TimeSpan.FromMinutes(5);

    private readonly SemaphoreSlim _lock = new(1, 1);
    private string? _cachedToken;
    private DateTimeOffset _expiresAtUtc = DateTimeOffset.MinValue;

    public async Task<string?> GetAccessTokenAsync(CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow();
        if (_cachedToken is not null && now < _expiresAtUtc - RefreshMargin)
        {
            return _cachedToken;
        }

        await _lock.WaitAsync(ct);
        try
        {
            now = timeProvider.GetUtcNow();
            if (_cachedToken is not null && now < _expiresAtUtc - RefreshMargin)
            {
                return _cachedToken;
            }

            var assertion = CreateJwtAssertion(now);
            using var content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer",
                ["assertion"] = assertion
            });

            using var response = await httpClient.PostAsync(serviceAccount.TokenUri, content, ct);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "Failed to exchange Firebase service account JWT for OAuth2 access token (HTTP {StatusCode}).",
                    (int)response.StatusCode);
                return null;
            }

            var payload = await response.Content.ReadFromJsonAsync<TokenResponse>(ct);
            if (string.IsNullOrWhiteSpace(payload?.AccessToken))
            {
                logger.LogWarning("OAuth2 token response for Firebase service account was missing access_token.");
                return null;
            }

            var expiresInSeconds = payload.ExpiresIn > 0 ? payload.ExpiresIn : 3600;
            _cachedToken = payload.AccessToken;
            _expiresAtUtc = now.AddSeconds(expiresInSeconds);
            return _cachedToken;
        }
        finally
        {
            _lock.Release();
        }
    }

    internal string CreateJwtAssertion(DateTimeOffset nowUtc)
    {
        var iat = nowUtc.ToUnixTimeSeconds();
        var exp = nowUtc.AddHours(1).ToUnixTimeSeconds();

        var header = Base64UrlEncode(Encoding.UTF8.GetBytes("""{"alg":"RS256","typ":"JWT"}"""));
        var claimsJson = JsonSerializer.Serialize(new
        {
            iss = serviceAccount.ClientEmail,
            scope = FcmScope,
            aud = serviceAccount.TokenUri,
            iat,
            exp
        });
        var payload = Base64UrlEncode(Encoding.UTF8.GetBytes(claimsJson));
        var signingInput = $"{header}.{payload}";

        using var rsa = RSA.Create();
        rsa.ImportFromPem(serviceAccount.PrivateKeyPem);
        var signature = rsa.SignData(
            Encoding.ASCII.GetBytes(signingInput),
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);

        return $"{signingInput}.{Base64UrlEncode(signature)}";
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    public void Dispose() => _lock.Dispose();

    private sealed record TokenResponse(
        [property: System.Text.Json.Serialization.JsonPropertyName("access_token")] string? AccessToken,
        [property: System.Text.Json.Serialization.JsonPropertyName("expires_in")] int ExpiresIn);
}
