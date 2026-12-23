using System.Net;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Yuzuy.Api.Auth;

namespace Yuzuy.Api.Tests;

/// <summary>Request rate per user and body size (ADR 0012). Unknown routes and rejected bodies need no database.</summary>
public sealed class RequestLimitsTests : IClassFixture<WebApplicationFactory<Program>>
{
    private const string AnyRoute = "/api/does-not-exist";
    private readonly WebApplicationFactory<Program> _factory;

    public RequestLimitsTests(WebApplicationFactory<Program> factory) => _factory = Configure(factory);

    [Fact]
    public async Task TooManyRequests_Returns429ForThatUserOnly()
    {
        using var greedy = ClientFor("greedy");
        greedy.DefaultRequestHeaders.Add("Accept-Language", "es");
        greedy.DefaultRequestHeaders.Add("Origin", "https://app.getyuzuy.com");

        var limited = await SendUntilLimitedAsync(greedy);

        Assert.NotNull(limited);
        Assert.InRange(limited.Headers.RetryAfter?.Delta?.TotalSeconds ?? 0, 1, 60);
        Assert.Equal("application/problem+json", limited.Content.Headers.ContentType?.MediaType);
        Assert.Contains("Demasiadas peticiones.", await limited.Content.ReadAsStringAsync());
        // Without this header the web app could not read the message.
        Assert.True(limited.Headers.Contains("Access-Control-Allow-Origin"));

        using var other = ClientFor("other");
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(AnyRoute)).StatusCode);
    }

    [Fact]
    public async Task HealthProbes_AreNeverLimited()
    {
        using var client = _factory.CreateClient();
        for (var i = 0; i < RequestLimits.Burst * 2; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/alive")).StatusCode);
        }
    }

    [Fact]
    public async Task BodyOverOneMegabyte_Returns413()
    {
        // The in-memory test server doesn't enforce Kestrel's limits.
        await using var factory = new WebApplicationFactory<Program>();
        var kestrel = Configure(factory);
        kestrel.UseKestrel(0);
        kestrel.StartServer();
        using var client = kestrel.CreateClient();
        client.DefaultRequestHeaders.Add(DevHeaderAuthHandler.UserIdHeader, "big");
        using var body = new StringContent(
            $$"""{"name":"{{new string('x', (int)RequestLimits.MaxBodyBytes)}}"}""", Encoding.UTF8, "application/json");

        var response = await client.PostAsync("/api/teams", body);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    private static async Task<HttpResponseMessage?> SendUntilLimitedAsync(HttpClient client)
    {
        for (var i = 0; i < RequestLimits.Burst * 5; i++)
        {
            var response = await client.GetAsync(AnyRoute);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                Assert.True(i >= RequestLimits.Burst, $"Limited after only {i} requests.");
                return response;
            }
        }

        return null;
    }

    private HttpClient ClientFor(string user)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add(DevHeaderAuthHandler.UserIdHeader, $"{user}-{Guid.NewGuid():N}");
        return client;
    }

    private static WebApplicationFactory<Program> Configure(WebApplicationFactory<Program> factory) =>
        factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:yuzuydb", "");
            builder.UseSetting("Entra:TenantId", "");
            builder.UseSetting("Entra:ClientId", "");
            builder.UseSetting("Cors:AllowedOrigins", "https://app.getyuzuy.com");
        });
}
