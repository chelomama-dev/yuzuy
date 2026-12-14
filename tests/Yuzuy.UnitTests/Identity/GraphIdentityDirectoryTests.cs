using System.Net;
using Azure.Core;
using Yuzuy.Infrastructure.Identity;

namespace Yuzuy.UnitTests.Identity;

public sealed class GraphIdentityDirectoryTests
{
    private static readonly Guid Oid = Guid.Parse("8b0d6f8e-3c1a-4f2e-9a57-1d2c3b4a5e6f");

    [Fact]
    public async Task SoftDeletesThenPurges_WithTheBearerToken()
    {
        var handler = new RecordingHandler(HttpStatusCode.NoContent, HttpStatusCode.NoContent);

        await Directory(handler).DeleteUserAsync(Oid, CancellationToken.None);

        Assert.Collection(
            handler.Requests,
            r => Assert.Equal($"DELETE https://graph.microsoft.com/v1.0/users/{Oid}", r.Line),
            r => Assert.Equal($"DELETE https://graph.microsoft.com/v1.0/directory/deletedItems/{Oid}", r.Line));
        Assert.All(handler.Requests, r => Assert.Equal("Bearer test-token", r.Authorization));
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.NotFound, HttpStatusCode.NoContent)]
    public async Task AlreadyGoneOrOnlyInTheRecycleBin_Succeeds(HttpStatusCode soft, HttpStatusCode purge)
    {
        var handler = new RecordingHandler(soft, purge);

        await Directory(handler).DeleteUserAsync(Oid, CancellationToken.None);

        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task RecycleBinLagging_RetriesThePurge()
    {
        var handler = new RecordingHandler(
            HttpStatusCode.NoContent, HttpStatusCode.NotFound, HttpStatusCode.NotFound, HttpStatusCode.NoContent);

        await Directory(handler).DeleteUserAsync(Oid, CancellationToken.None);

        Assert.Equal(4, handler.Requests.Count);
        Assert.EndsWith($"deletedItems/{Oid}", handler.Requests[^1].Line);
    }

    [Fact]
    public async Task SoftDeletedButNeverInTheRecycleBin_Throws_SoTheQueueRetries()
    {
        var handler = new RecordingHandler(
            HttpStatusCode.NoContent, HttpStatusCode.NotFound, HttpStatusCode.NotFound, HttpStatusCode.NotFound,
            HttpStatusCode.NotFound);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => Directory(handler).DeleteUserAsync(Oid, CancellationToken.None));
        Assert.Equal(1 + GraphIdentityDirectory.PurgeAttempts, handler.Requests.Count);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task GraphErrors_Throw_WithTheStatus(HttpStatusCode status)
    {
        var handler = new RecordingHandler(status);

        var ex = await Assert.ThrowsAsync<HttpRequestException>(
            () => Directory(handler).DeleteUserAsync(Oid, CancellationToken.None));

        Assert.Equal(status, ex.StatusCode);
        Assert.Single(handler.Requests);
    }

    private static GraphIdentityDirectory Directory(RecordingHandler handler) =>
        new(new HttpClient(handler), new StaticTokenCredential(), TimeSpan.Zero);

    private sealed class StaticTokenCredential : TokenCredential
    {
        private static readonly AccessToken Token = new("test-token", DateTimeOffset.MaxValue);

        public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken)
        {
            Assert.Equal(["https://graph.microsoft.com/.default"], requestContext.Scopes);
            return Token;
        }

        public override ValueTask<AccessToken> GetTokenAsync(
            TokenRequestContext requestContext, CancellationToken cancellationToken) =>
            ValueTask.FromResult(GetToken(requestContext, cancellationToken));
    }

    private sealed class RecordingHandler(params HttpStatusCode[] statuses) : HttpMessageHandler
    {
        public List<(string Line, string? Authorization)> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(($"{request.Method} {request.RequestUri}", request.Headers.Authorization?.ToString()));
            var status = statuses[Requests.Count - 1];
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent("{\"error\":{}}") });
        }
    }
}
