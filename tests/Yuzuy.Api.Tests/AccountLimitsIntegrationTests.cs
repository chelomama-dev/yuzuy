using System.Net;
using System.Net.Http.Json;

namespace Yuzuy.Api.Tests;

/// <summary>Limits per user and per team (ADR 0012), including against requests sent in parallel on purpose.</summary>
[Collection(ApiTestCollection.Name)]
public sealed class AccountLimitsIntegrationTests(YuzuyApiFixture fixture)
{
    // As many as one user may have in progress at once, so the rate limiter lets them all through.
    private const int Parallel = 10;

    [Fact]
    public async Task CreateTeam_SixthTeam_Returns409UntilOneIsLeft()
    {
        using var client = fixture.CreateClientForNewUser();
        var first = await client.PostAsync("/api/teams", new { name = "First" }, HttpStatusCode.Created);
        for (var i = 1; i < 5; i++)
        {
            await client.CreateTeamAsync();
        }

        var problem = await client.PostAsync("/api/teams", new { name = "Sixth" }, HttpStatusCode.Conflict);
        Assert.Equal("You have reached the limit of 5 teams. Leave one to create or join another.", problem.Id("detail"));

        var userId = first.GetProperty("members")[0].Id("userId");
        await client.DeleteAsync($"/api/teams/{first.Id("teamId")}/members/{userId}", HttpStatusCode.NoContent);
        await client.CreateTeamAsync();
    }

    [Fact]
    public async Task CreateTeam_InParallel_NeverPassesTheLimit()
    {
        using var client = fixture.CreateClientForNewUser();
        await client.GetAsync("/api/me", HttpStatusCode.OK);

        var created = await CountCreatedAsync(_ => client.PostAsJsonAsync("/api/teams", new { name = "Race" }));

        Assert.Equal(5, created);
    }

    [Fact]
    public async Task CreateMonitor_InParallel_NeverPassesTheLimit()
    {
        using var client = fixture.CreateClientForNewUser();
        var teamId = await client.CreateTeamAsync();
        for (var i = 0; i < 17; i++)
        {
            await client.CreateMonitorAsync(teamId);
        }

        var created = await CountCreatedAsync(
            _ => client.PostAsJsonAsync($"/api/teams/{teamId}/monitors", ApiTestExtensions.MonitorBody()));

        Assert.Equal(3, created);
    }

    [Fact]
    public async Task CreateProject_InParallel_NeverPassesTheLimit()
    {
        using var client = fixture.CreateClientForNewUser();
        var teamId = await client.CreateTeamAsync();
        var projects = $"/api/teams/{teamId}/projects";
        for (var i = 0; i < 17; i++)
        {
            await client.PostAsync(projects, new { name = $"P{i}" }, HttpStatusCode.Created);
        }

        Assert.Equal(3, await CountCreatedAsync(i => client.PostAsJsonAsync(projects, new { name = $"Race {i}" })));

        var problem = await client.PostAsync(projects, new { name = "One more" }, HttpStatusCode.Conflict);
        Assert.Equal("The team has reached its limit of 20 projects.", problem.Id("detail"));
    }

    [Fact]
    public async Task Invite_InParallel_CountsMembersAndOpenInvitations()
    {
        using var admin = fixture.CreateClientForNewUser();
        var teamId = await admin.CreateTeamAsync();
        var invitations = $"/api/teams/{teamId}/invitations";
        for (var i = 0; i < 16; i++)
        {
            await admin.PostAsync(invitations, new { email = $"guest{i}@getyuzuy.com" }, HttpStatusCode.Created);
        }

        // The admin is one member and 16 invitations are open: three places left.
        Assert.Equal(3, await CountCreatedAsync(
            i => admin.PostAsJsonAsync(invitations, new { email = $"race{i}@getyuzuy.com" })));

        var problem = await admin.PostAsync(invitations, new { email = "late@getyuzuy.com" }, HttpStatusCode.Conflict);
        Assert.Equal("The team has reached its limit of 20 members, counting pending invitations.", problem.Id("detail"));
    }

    [Fact]
    public async Task AcceptInvitation_AlreadyInFiveTeams_Returns409AndKeepsTheInvitation()
    {
        using var admin = fixture.CreateClientForNewUser();
        var id = Guid.NewGuid().ToString("N");
        using var guest = fixture.CreateClientForUser($"oid-{id}", $"{id}@getyuzuy.com", "Guest");
        var ownTeams = new List<string>();
        for (var i = 0; i < 5; i++)
        {
            ownTeams.Add(await guest.CreateTeamAsync());
        }

        var teamId = await admin.CreateTeamAsync();
        var invitation = await admin.PostAsync(
            $"/api/teams/{teamId}/invitations", new { email = $"{id}@getyuzuy.com" }, HttpStatusCode.Created);
        var accept = $"/api/invitations/{invitation.Id("invitationId")}/accept";

        await guest.PostAsync(accept, null, HttpStatusCode.Conflict);

        var userId = (await guest.GetAsync("/api/me", HttpStatusCode.OK)).Id("userId");
        await guest.DeleteAsync($"/api/teams/{ownTeams[0]}/members/{userId}", HttpStatusCode.NoContent);
        await guest.PostAsync(accept, null, HttpStatusCode.OK);
    }

    private static async Task<int> CountCreatedAsync(Func<int, Task<HttpResponseMessage>> send)
    {
        var responses = await Task.WhenAll(Enumerable.Range(0, Parallel).Select(send));
        Assert.All(responses, r => Assert.True(
            r.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict, $"Unexpected {(int)r.StatusCode}"));
        return responses.Count(r => r.StatusCode == HttpStatusCode.Created);
    }
}
