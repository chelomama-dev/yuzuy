using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Yuzuy.Api.Auth;
using Yuzuy.Application.AccessTokens;
using Yuzuy.Infrastructure.Persistence;

namespace Yuzuy.Api.Tests;

/// <summary>What an access token can and can't do, and when it stops working.</summary>
[Collection(ApiTestCollection.Name)]
public sealed class AccessTokensIntegrationTests(YuzuyApiFixture fixture)
{
    [Fact]
    public async Task WriteToken_ManagesTheMonitorsOfItsTeam()
    {
        using var owner = fixture.CreateClientForNewUser();
        var teamId = await owner.CreateTeamAsync();
        using var cli = await TokenClientAsync(owner, teamId, "write");

        var monitorId = (await cli.CreateMonitorAsync(teamId)).Id("monitorId");
        await cli.PatchAsync($"/api/teams/{teamId}/monitors/{monitorId}", new { isPaused = true }, HttpStatusCode.OK);
        var heartbeat = await cli.PostAsync(
            $"/api/teams/{teamId}/heartbeats", new { name = "Backup", periodSeconds = 86400 }, HttpStatusCode.Created);
        Assert.StartsWith("/hb/", heartbeat.Id("pingPath"));
        await cli.DeleteAsync($"/api/teams/{teamId}/monitors/{monitorId}", HttpStatusCode.NoContent);

        var tokens = await owner.GetAsync($"/api/teams/{teamId}/access-tokens", HttpStatusCode.OK);
        var listed = Assert.Single(tokens.GetProperty("tokens").EnumerateArray());
        Assert.NotEqual(JsonValueKind.Null, listed.GetProperty("lastUsedAt").ValueKind);
        Assert.False(listed.TryGetProperty("token", out _));
    }

    [Fact]
    public async Task ReadToken_ReadsButNeverWritesNorSeesThePingUrl()
    {
        using var owner = fixture.CreateClientForNewUser();
        var teamId = await owner.CreateTeamAsync();
        var monitorId = (await owner.CreateMonitorAsync(teamId)).Id("monitorId");
        var heartbeatId = (await owner.PostAsync(
            $"/api/teams/{teamId}/heartbeats", new { name = "Backup", periodSeconds = 86400 }, HttpStatusCode.Created)).Id("monitorId");
        using var cli = await TokenClientAsync(owner, teamId, "read");

        await cli.GetAsync($"/api/teams/{teamId}/monitors/{monitorId}", HttpStatusCode.OK);
        await cli.GetAsync($"/api/teams/{teamId}/incidents", HttpStatusCode.OK);
        var heartbeat = await cli.GetAsync($"/api/teams/{teamId}/heartbeats/{heartbeatId}", HttpStatusCode.OK);
        Assert.Equal(JsonValueKind.Null, heartbeat.GetProperty("pingPath").ValueKind);

        var problem = await cli.PostAsync(
            $"/api/teams/{teamId}/monitors", ApiTestExtensions.MonitorBody(), HttpStatusCode.Forbidden);
        Assert.Equal("This access token is read-only.", problem.Id("detail"));
        await cli.PatchAsync($"/api/teams/{teamId}/monitors/{monitorId}", new { isPaused = true }, HttpStatusCode.Forbidden);
        await cli.DeleteAsync($"/api/teams/{teamId}/monitors/{monitorId}", HttpStatusCode.Forbidden);
        await cli.PostAsync($"/api/teams/{teamId}/monitors/{monitorId}/check-now", null, HttpStatusCode.Forbidden);
        await cli.PostAsync($"/api/teams/{teamId}/heartbeats/{heartbeatId}/rotate-token", null, HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Token_CannotTouchTheAccountTheTeamNorOtherTokens(bool withEntra)
    {
        using var owner = fixture.CreateClientForNewUser();
        var teamId = await owner.CreateTeamAsync();
        var token = await CreateTokenAsync(owner, teamId, "write");
        // With Entra the policies are the production ones. The token never reaches the JWT handler.
        await using var factory = fixture.Factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Entra:TenantId", withEntra ? Guid.NewGuid().ToString() : "");
            builder.UseSetting("Entra:ClientId", withEntra ? Guid.NewGuid().ToString() : "");
        });
        using var cli = WithToken(factory.CreateClient(), token);

        await cli.GetAsync($"/api/teams/{teamId}/monitors", HttpStatusCode.OK);
        await cli.GetAsync("/api/me", HttpStatusCode.Forbidden);
        await cli.DeleteAsync("/api/me", HttpStatusCode.Forbidden);
        await cli.PostAsync("/api/teams", new { name = "Another" }, HttpStatusCode.Forbidden);
        await cli.GetAsync($"/api/teams/{teamId}", HttpStatusCode.Forbidden);
        await cli.PatchAsync($"/api/teams/{teamId}", new { name = "Renamed" }, HttpStatusCode.Forbidden);
        await cli.PostAsync($"/api/teams/{teamId}/invitations", new { email = "x@example.com" }, HttpStatusCode.Forbidden);
        await cli.GetAsync($"/api/teams/{teamId}/access-tokens", HttpStatusCode.Forbidden);
        await cli.PostAsync(
            $"/api/teams/{teamId}/access-tokens", new { name = "Copy", scope = "write" }, HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Token_OnlyWorksInItsOwnTeam()
    {
        using var owner = fixture.CreateClientForNewUser();
        var teamId = await owner.CreateTeamAsync();
        var otherTeamId = await owner.CreateTeamAsync();
        using var cli = await TokenClientAsync(owner, teamId, "write");

        await cli.GetAsync($"/api/teams/{otherTeamId}/monitors", HttpStatusCode.NotFound);
        await cli.PostAsync($"/api/teams/{otherTeamId}/monitors", ApiTestExtensions.MonitorBody(), HttpStatusCode.NotFound);

        // Not even its owner finds it through the other team.
        var tokenId = (await owner.GetAsync($"/api/teams/{teamId}/access-tokens", HttpStatusCode.OK))
            .GetProperty("tokens")[0].Id("tokenId");
        await owner.DeleteAsync($"/api/teams/{otherTeamId}/access-tokens/{tokenId}", HttpStatusCode.NotFound);
        await cli.GetAsync($"/api/teams/{teamId}/monitors", HttpStatusCode.OK);
    }

    [Fact]
    public async Task CurrentToken_DescribesItself()
    {
        using var owner = fixture.CreateClientForNewUser();
        var teamId = await owner.CreateTeamAsync();
        using var cli = await TokenClientAsync(owner, teamId, "read");

        var current = await cli.GetAsync("/api/token", HttpStatusCode.OK);

        Assert.Equal(teamId, current.Id("teamId"));
        Assert.Equal("Core API", current.Id("teamName"));
        Assert.Equal("CI", current.Id("name"));
        Assert.Equal("read", current.Id("scope"));
        await owner.GetAsync("/api/token", HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task RevokedToken_StopsWorkingAtOnce()
    {
        using var owner = fixture.CreateClientForNewUser();
        var teamId = await owner.CreateTeamAsync();
        var created = await CreateAsync(owner, teamId, "read");
        using var cli = WithToken(fixture.CreateAnonymousClient(), created.Id("token"));
        await cli.GetAsync("/api/token", HttpStatusCode.OK);

        await owner.DeleteAsync($"/api/teams/{teamId}/access-tokens/{created.Id("tokenId")}", HttpStatusCode.NoContent);

        await cli.GetAsync("/api/token", HttpStatusCode.Unauthorized);
        await cli.GetAsync($"/api/teams/{teamId}/monitors", HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ExpiredToken_IsRejectedButStillListed()
    {
        using var owner = fixture.CreateClientForNewUser();
        var teamId = await owner.CreateTeamAsync();
        var created = await CreateAsync(owner, teamId, "read");
        var tokenId = Guid.Parse(created.Id("tokenId"));
        await WithDbAsync(db => db.AccessTokens
            .Where(t => t.Id == tokenId)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.ExpiresAtUtc, DateTimeOffset.UtcNow.AddSeconds(-1))));

        using var cli = WithToken(fixture.CreateAnonymousClient(), created.Id("token"));
        await cli.GetAsync("/api/token", HttpStatusCode.Unauthorized);

        var tokens = await owner.GetAsync($"/api/teams/{teamId}/access-tokens", HttpStatusCode.OK);
        Assert.Equal(1, tokens.GetProperty("tokens").GetArrayLength());
    }

    [Fact]
    public async Task TokensOfAMember_AreTheirsAlone_AndDieWhenTheyLeave()
    {
        using var admin = fixture.CreateClientForNewUser();
        var teamId = await admin.CreateTeamAsync();
        var email = $"{Guid.NewGuid():N}@getyuzuy.com";
        using var member = fixture.CreateClientForUser($"oid-{email}", email, "Member");
        var memberId = (await member.GetAsync("/api/me", HttpStatusCode.OK)).Id("userId");
        var invitation = await admin.PostAsync($"/api/teams/{teamId}/invitations", new { email }, HttpStatusCode.Created);
        await member.PostAsync($"/api/invitations/{invitation.Id("invitationId")}/accept", null, HttpStatusCode.OK);

        var created = await CreateAsync(member, teamId, "write");
        using var cli = WithToken(fixture.CreateAnonymousClient(), created.Id("token"));
        await cli.GetAsync($"/api/teams/{teamId}/monitors", HttpStatusCode.OK);

        var adminTokens = await admin.GetAsync($"/api/teams/{teamId}/access-tokens", HttpStatusCode.OK);
        Assert.Equal(0, adminTokens.GetProperty("tokens").GetArrayLength());
        await admin.DeleteAsync($"/api/teams/{teamId}/access-tokens/{created.Id("tokenId")}", HttpStatusCode.NotFound);

        await admin.DeleteAsync($"/api/teams/{teamId}/members/{memberId}", HttpStatusCode.NoContent);

        await cli.GetAsync($"/api/teams/{teamId}/monitors", HttpStatusCode.Unauthorized);
        await member.GetAsync($"/api/teams/{teamId}/access-tokens", HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DeletingTheAccount_DeletesItsTokens()
    {
        using var owner = fixture.CreateClientForNewUser();
        var teamId = await owner.CreateTeamAsync();
        using var cli = await TokenClientAsync(owner, teamId, "read");

        await owner.DeleteAsync("/api/me", HttpStatusCode.NoContent);

        await cli.GetAsync("/api/token", HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("", "read", 30, "name")]
    [InlineData("CI", "admin", 30, "scope")]
    [InlineData("CI", null, 30, "scope")]
    [InlineData("CI", "read", 0, "expiresInDays")]
    [InlineData("CI", "read", 366, "expiresInDays")]
    public async Task Create_InvalidFields_Return400(string name, string? scope, int expiresInDays, string field)
    {
        using var owner = fixture.CreateClientForNewUser();
        var teamId = await owner.CreateTeamAsync();

        var problem = await owner.PostAsync(
            $"/api/teams/{teamId}/access-tokens", new { name, scope, expiresInDays }, HttpStatusCode.BadRequest);

        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _));
    }

    [Fact]
    public async Task Create_InParallel_NeverPassesTheLimit()
    {
        using var owner = fixture.CreateClientForNewUser();
        var teamId = await owner.CreateTeamAsync();
        for (var i = 0; i < 7; i++)
        {
            await CreateAsync(owner, teamId, "read");
        }

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => owner.PostAsJsonAsync(
            $"/api/teams/{teamId}/access-tokens", new { name = "CI", scope = "read" })));

        Assert.Equal(3, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(5, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Database_OnlyStoresTheHash()
    {
        using var owner = fixture.CreateClientForNewUser();
        var teamId = await owner.CreateTeamAsync();
        var token = await CreateTokenAsync(owner, teamId, "read");
        Assert.Matches("^yzy_[A-Za-z0-9_-]{43}$", token);

        var stored = await WithDbAsync(db => db.AccessTokens.SingleAsync(t => t.TeamId == Guid.Parse(teamId)));

        Assert.Equal(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token)), stored.TokenHash);
    }

    [Fact]
    public async Task UnknownTokens_AreLimitedPerAddress_WithoutLockingOutTheRest()
    {
        await using var factory = fixture.Factory.WithWebHostBuilder(_ => { });
        using var owner = YuzuyApiFixture.CreateClientForUser(factory, $"oid-{Guid.NewGuid():N}", "a@getyuzuy.com", "A");
        var teamId = await owner.CreateTeamAsync();
        var token = await CreateTokenAsync(owner, teamId, "read");

        // Malformed ones cost nothing, so they don't count.
        for (var i = 0; i < AccessTokenLookupLimiter.UnknownBurst * 2; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await GuessAsync("yzy_short", "203.0.113.1")).StatusCode);
        }

        var inParallel = await Task.WhenAll(Enumerable.Range(0, 200)
            .Select(_ => GuessAsync(AccessTokenSecret.Create(), "203.0.113.1")));
        AssertLimited(inParallel, AccessTokenLookupLimiter.UnknownBurst + AccessTokenLookupLimiter.MaxInProgress);

        // Slower than the burst but faster than the refill: a partly refilled bucket must not let them through.
        var paced = new List<HttpResponseMessage>();
        for (var i = 0; i < 100; i++)
        {
            paced.Add(await GuessAsync(AccessTokenSecret.Create(), "203.0.113.1"));
            await Task.Delay(20);
        }

        AssertLimited(paced, 10);
        Assert.NotNull(paced.First(r => r.StatusCode == HttpStatusCode.TooManyRequests).Headers.RetryAfter);

        Assert.Equal(HttpStatusCode.OK, (await GuessAsync(token, "203.0.113.2")).StatusCode);
        // A signed-in person behind the blocked address is not affected.
        owner.DefaultRequestHeaders.Add("CF-Connecting-IP", "203.0.113.1");
        await owner.GetAsync("/api/me", HttpStatusCode.OK);

        async Task<HttpResponseMessage> GuessAsync(string value, string address)
        {
            using var client = WithToken(factory.CreateClient(), value);
            client.DefaultRequestHeaders.Add("CF-Connecting-IP", address);
            return await client.GetAsync("/api/token");
        }

        static void AssertLimited(IReadOnlyCollection<HttpResponseMessage> responses, int maxLookups)
        {
            var lookups = responses.Count(r => r.StatusCode == HttpStatusCode.Unauthorized);
            Assert.InRange(lookups, 0, maxLookups);
            Assert.Equal(responses.Count - lookups, responses.Count(r => r.StatusCode == HttpStatusCode.TooManyRequests));
        }
    }

    [Fact]
    public async Task ValidToken_IsLimitedBeforeItIsLookedUp()
    {
        using var limiter = new AccessTokenLookupLimiter();
        var http = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        var token = AccessTokenSecret.Create();

        var started = 0;
        while (started < RequestLimits.Burst * 5 && await limiter.TryStartAsync(http, token, default) is { } lookup)
        {
            lookup.Dispose();
            started++;
        }

        Assert.InRange(started, RequestLimits.Burst, RequestLimits.Burst * 2);
        using var other = await limiter.TryStartAsync(http, AccessTokenSecret.Create(), default);
        Assert.NotNull(other);
    }

    [Fact]
    public async Task ABusyToken_DoesNotUseUpTheLimitOfItsOwner()
    {
        using var owner = fixture.CreateClientForNewUser();
        var teamId = await owner.CreateTeamAsync();
        using var cli = await TokenClientAsync(owner, teamId, "read");

        HttpStatusCode status;
        var requests = 0;
        do
        {
            status = (await cli.GetAsync("/api/token")).StatusCode;
            requests++;
        } while (status != HttpStatusCode.TooManyRequests && requests < RequestLimits.Burst * 5);

        Assert.Equal(HttpStatusCode.TooManyRequests, status);
        await owner.GetAsync("/api/me", HttpStatusCode.OK);
    }

    private static Task<JsonElement> CreateAsync(HttpClient owner, string teamId, string scope) =>
        owner.PostAsync($"/api/teams/{teamId}/access-tokens", new { name = "CI", scope }, HttpStatusCode.Created);

    private static async Task<string> CreateTokenAsync(HttpClient owner, string teamId, string scope) =>
        (await CreateAsync(owner, teamId, scope)).Id("token");

    private async Task<HttpClient> TokenClientAsync(HttpClient owner, string teamId, string scope) =>
        WithToken(fixture.CreateAnonymousClient(), await CreateTokenAsync(owner, teamId, scope));

    private static HttpClient WithToken(HttpClient client, string token)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task<T> WithDbAsync<T>(Func<YuzuyDbContext, Task<T>> action)
    {
        using var scope = fixture.Factory.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<YuzuyDbContext>());
    }
}
