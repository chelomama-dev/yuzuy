using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Yuzuy.Infrastructure.Notifications;

namespace Yuzuy.UnitTests.Notifications;

public sealed class ServiceAccountFcmAccessTokenProviderTests
{
    [Fact]
    public async Task GetAccessTokenAsync_ExchangesSignedJwtAndCachesUntilNearExpiry()
    {
        using var rsa = RSA.Create(2048);
        var privateKeyPem = rsa.ExportPkcs8PrivateKeyPem();
        var account = new FirebaseServiceAccount(
            "yuzuy-test",
            "fcm@yuzuy-test.iam.gserviceaccount.com",
            privateKeyPem,
            "https://oauth2.googleapis.com/token");

        var callCount = 0;
        string? capturedBody = null;
        var handler = new StubHttpMessageHandler(async (req, ct) =>
        {
            callCount++;
            capturedBody = await req.Content!.ReadAsStringAsync(ct);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    $$"""{"access_token":"token-{{callCount}}","expires_in":3600}""",
                    Encoding.UTF8,
                    "application/json")
            };
        });

        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
        using var http = new HttpClient(handler);
        using var provider = new ServiceAccountFcmAccessTokenProvider(
            http,
            account,
            clock,
            NullLogger<ServiceAccountFcmAccessTokenProvider>.Instance);

        var first = await provider.GetAccessTokenAsync(CancellationToken.None);
        var second = await provider.GetAccessTokenAsync(CancellationToken.None);

        Assert.Equal("token-1", first);
        Assert.Equal("token-1", second);
        Assert.Equal(1, callCount);
        Assert.NotNull(capturedBody);
        Assert.Contains("grant_type=urn%3Aietf%3Aparams%3Aoauth%3Agrant-type%3Ajwt-bearer", capturedBody);

        // Advance within the 5-minute refresh window -> fetches a fresh token.
        clock.Advance(TimeSpan.FromMinutes(56));
        var refreshed = await provider.GetAccessTokenAsync(CancellationToken.None);
        Assert.Equal("token-2", refreshed);
        Assert.Equal(2, callCount);
    }

    [Fact]
    public void FromStream_ParsesValidServiceAccountJson()
    {
        var json = """
            {
              "project_id": "yuzuy-demo",
              "client_email": "bot@yuzuy-demo.iam.gserviceaccount.com",
              "private_key": "-----BEGIN PRIVATE KEY-----\nTEST\n-----END PRIVATE KEY-----\n"
            }
            """;
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));

        var parsed = FirebaseServiceAccount.FromStream(stream);

        Assert.Equal("yuzuy-demo", parsed.ProjectId);
        Assert.Equal("bot@yuzuy-demo.iam.gserviceaccount.com", parsed.ClientEmail);
        Assert.Equal(FirebaseServiceAccount.DefaultTokenUri, parsed.TokenUri);
    }

    [Fact]
    public void FromJson_ParsesInlineServiceAccountJson()
    {
        var json = """
            {
              "project_id": "yuzuy-prod",
              "client_email": "fcm@yuzuy-prod.iam.gserviceaccount.com",
              "private_key": "-----BEGIN PRIVATE KEY-----\nTEST\n-----END PRIVATE KEY-----\n"
            }
            """;

        var parsed = FirebaseServiceAccount.FromJson(json);

        Assert.Equal("yuzuy-prod", parsed.ProjectId);
        Assert.Equal("fcm@yuzuy-prod.iam.gserviceaccount.com", parsed.ClientEmail);
        Assert.Equal(FirebaseServiceAccount.DefaultTokenUri, parsed.TokenUri);
    }

    private sealed class MutableTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        private DateTimeOffset _utcNow = utcNow;
        public override DateTimeOffset GetUtcNow() => _utcNow;
        public void Advance(TimeSpan delta) => _utcNow = _utcNow.Add(delta);
    }

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => responder(request, cancellationToken);
    }
}
