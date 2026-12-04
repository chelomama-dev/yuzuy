using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Yuzuy.Api.Tests;

/// <summary>Store-review sign-in (ADR 0005, POST /api/auth/reviewer in docs/api.md).</summary>
[Collection(ApiTestCollection.Name)]
public sealed class ReviewerAccessIntegrationTests(YuzuyApiFixture fixture)
{
    private const string Email = "reviewer@example.com";
    private static readonly string SigningKey = Convert.ToBase64String(new byte[32].Select((_, i) => (byte)(i + 1)).ToArray());

    [Fact]
    public async Task SignIn_IsNotFound_WhileReviewerAccessIsDisabled()
    {
        using var client = fixture.CreateAnonymousClient();

        await client.PostAsync("/api/auth/reviewer", new { email = Email }, HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("someone@example.com")]
    [InlineData("reviewer@example.co")]
    [InlineData("")]
    [InlineData(null)]
    public async Task SignIn_WithAnotherEmail_IsUnauthorized(string? email)
    {
        await using var factory = WithReviewerAccess();
        using var client = factory.CreateClient();

        await client.PostAsync("/api/auth/reviewer", new { email }, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task SignIn_ReturnsAWorkingToken_AndSeedsTheDemoTeamOnce()
    {
        await using var factory = WithReviewerAccess();
        using var anonymous = factory.CreateClient();

        var first = await anonymous.PostAsync(
            "/api/auth/reviewer", new { email = "  REVIEWER@example.com " }, HttpStatusCode.OK);
        Assert.Equal("Bearer", first.Id("tokenType"));
        Assert.True(first.GetProperty("expiresAt").GetDateTimeOffset() > DateTimeOffset.UtcNow.AddHours(23));

        using var reviewer = factory.CreateClient();
        reviewer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", first.Id("accessToken"));

        var me = await reviewer.GetAsync("/api/me", HttpStatusCode.OK);
        Assert.Equal(Email, me.Id("email"));
        var team = Assert.Single(me.GetProperty("teams").EnumerateArray());
        Assert.Equal("Equipo demo", team.Id("name"));

        var teamId = team.Id("teamId");
        var monitors = await reviewer.GetAsync($"/api/teams/{teamId}/monitors", HttpStatusCode.OK);
        Assert.Equal(4, monitors.GetProperty("monitors").GetArrayLength());
        var projects = await reviewer.GetAsync($"/api/teams/{teamId}/projects", HttpStatusCode.OK);
        Assert.Equal("Servicios públicos", Assert.Single(projects.GetProperty("projects").EnumerateArray()).Id("name"));

        // A leftover password field from older app builds is ignored.
        await anonymous.PostAsync("/api/auth/reviewer", new { email = Email, password = "anything" }, HttpStatusCode.OK);
        Assert.Single((await reviewer.GetAsync("/api/me", HttpStatusCode.OK)).GetProperty("teams").EnumerateArray());
    }

    [Fact]
    public async Task ReviewerToken_SignedWithAnotherKey_IsRejected()
    {
        await using var factory = WithReviewerAccess();
        using var client = factory.CreateClient();
        var forged = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "yuzuy-reviewer",
            Audience = "yuzuy-api",
            Expires = DateTime.UtcNow.AddHours(1),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(new byte[32]), SecurityAlgorithms.HmacSha256),
            Subject = new ClaimsIdentity([new Claim("oid", "yuzuy-store-reviewer"), new Claim("scp", "access_as_user")])
        });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", forged);

        await client.GetAsync("/api/me", HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task DevHeaders_StillWork_WhenReviewerAccessIsEnabled()
    {
        await using var factory = WithReviewerAccess();
        using var client = YuzuyApiFixture.CreateClientForUser(factory, "oid-rev-dev", "rev-dev@getyuzuy.com", "Dev");

        Assert.Equal("rev-dev@getyuzuy.com", (await client.GetAsync("/api/me", HttpStatusCode.OK)).Id("email"));
    }

    private WebApplicationFactory<Program> WithReviewerAccess() =>
        fixture.Factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ReviewerAccess:Enabled", "true");
            builder.UseSetting("ReviewerAccess:Email", Email);
            builder.UseSetting("ReviewerAccess:SigningKey", SigningKey);
        });
}
