using System.Net;
using System.Net.Http.Json;

namespace Yuzuy.Api.Tests;

[Collection(ApiTestCollection.Name)]
public sealed class ProjectsIntegrationTests(YuzuyApiFixture fixture)
{
    [Fact]
    public async Task Projects_CreateListRenameDelete()
    {
        using var client = fixture.CreateClientForNewUser();
        var teamId = await client.CreateTeamAsync();
        var projects = $"/api/teams/{teamId}/projects";

        var response = await client.PostAsJsonAsync(projects, new { name = "  Staging " });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var staging = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        var stagingId = staging.Id("projectId");
        Assert.Equal($"{projects}/{stagingId}", response.Headers.Location!.ToString());
        Assert.Equal("Staging", staging.Id("name"));
        Assert.Equal(0, staging.GetProperty("monitorCount").GetInt32());
        Assert.True(staging.TryGetProperty("createdAt", out _));

        await client.PostAsync(projects, new { name = "Pagos" }, HttpStatusCode.Created);
        await client.CreateMonitorAsync(teamId, ApiTestExtensions.MonitorBody(projectId: stagingId));

        var list = (await client.GetAsync(projects, HttpStatusCode.OK)).GetProperty("projects").EnumerateArray().ToList();
        Assert.Equal(["Pagos", "Staging"], list.Select(p => p.Id("name")));
        Assert.Equal(1, list[1].GetProperty("monitorCount").GetInt32());

        var renamed = await client.PatchAsync($"{projects}/{stagingId}", new { name = "Preproducción" }, HttpStatusCode.OK);
        Assert.Equal("Preproducción", renamed.Id("name"));
        Assert.Equal(1, renamed.GetProperty("monitorCount").GetInt32());

        await client.DeleteAsync($"{projects}/{stagingId}", HttpStatusCode.NoContent);
        await client.DeleteAsync($"{projects}/{stagingId}", HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DeleteProject_UnassignsItsMonitorsWithoutDeletingThem()
    {
        using var client = fixture.CreateClientForNewUser();
        var teamId = await client.CreateTeamAsync();
        var projectId = (await client.PostAsync($"/api/teams/{teamId}/projects", new { name = "Producción" }, HttpStatusCode.Created)).Id("projectId");
        var monitor = await client.CreateMonitorAsync(teamId, ApiTestExtensions.MonitorBody(projectId: projectId));
        Assert.Equal(projectId, monitor.Id("projectId"));

        await client.DeleteAsync($"/api/teams/{teamId}/projects/{projectId}", HttpStatusCode.NoContent);

        var after = await client.GetAsync($"/api/teams/{teamId}/monitors/{monitor.Id("monitorId")}", HttpStatusCode.OK);
        Assert.Null(after.GetProperty("projectId").GetString());
    }

    [Fact]
    public async Task DuplicateName_InSameTeam_Returns409InTheRequestLanguage_ButIsFineInAnotherTeam()
    {
        using var client = fixture.CreateClientForNewUser();
        var teamId = await client.CreateTeamAsync();
        var otherTeamId = await client.CreateTeamAsync();
        await client.PostAsync($"/api/teams/{teamId}/projects", new { name = "Producción" }, HttpStatusCode.Created);
        var other = await client.PostAsync($"/api/teams/{teamId}/projects", new { name = "Staging" }, HttpStatusCode.Created);

        var duplicate = await client.PostAsync($"/api/teams/{teamId}/projects", new { name = " producción" }, HttpStatusCode.Conflict);
        Assert.Equal("There is already a project with that name in the team.", duplicate.Id("detail"));

        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("es-ES,es;q=0.9,en;q=0.8");

        var rename = await client.PatchAsync($"/api/teams/{teamId}/projects/{other.Id("projectId")}", new { name = "PRODUCCIÓN" }, HttpStatusCode.Conflict);
        Assert.Equal("Ya existe un proyecto con ese nombre en el equipo.", rename.Id("detail"));

        // Changing only the case of its own name is not a conflict.
        await client.PatchAsync($"/api/teams/{teamId}/projects/{other.Id("projectId")}", new { name = "STAGING" }, HttpStatusCode.OK);
        await client.PostAsync($"/api/teams/{otherTeamId}/projects", new { name = "Producción" }, HttpStatusCode.Created);
    }

    [Fact]
    public async Task ConcurrentCreatesWithTheSameName_OnlyOneSucceeds()
    {
        using var client = fixture.CreateClientForNewUser();
        var teamId = await client.CreateTeamAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ =>
            client.PostAsJsonAsync($"/api/teams/{teamId}/projects", new { name = "Race" })));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(7, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx")] // 81
    public async Task InvalidName_Returns400WithErrors(string? name)
    {
        using var client = fixture.CreateClientForNewUser();
        var teamId = await client.CreateTeamAsync();

        var problem = await client.PostAsync($"/api/teams/{teamId}/projects", new { name }, HttpStatusCode.BadRequest);

        Assert.True(problem.GetProperty("errors").TryGetProperty("name", out _));
    }

    [Fact]
    public async Task Outsider_AndOtherTeamsProjects_AlwaysGet404()
    {
        using var owner = fixture.CreateClientForNewUser();
        using var outsider = fixture.CreateClientForNewUser();
        var teamId = await owner.CreateTeamAsync();
        var outsiderTeamId = await outsider.CreateTeamAsync();
        var projectId = (await owner.PostAsync($"/api/teams/{teamId}/projects", new { name = "P" }, HttpStatusCode.Created)).Id("projectId");

        // Through the owner's team, and by guessing the id through their own team.
        await outsider.GetAsync($"/api/teams/{teamId}/projects", HttpStatusCode.NotFound);
        await outsider.PostAsync($"/api/teams/{teamId}/projects", new { name = "X" }, HttpStatusCode.NotFound);
        await outsider.PostAsync($"/api/teams/{teamId}/projects", new { name = "" }, HttpStatusCode.NotFound);
        foreach (var team in new[] { teamId, outsiderTeamId, Guid.NewGuid().ToString() })
        {
            await outsider.PatchAsync($"/api/teams/{team}/projects/{projectId}", new { name = "X" }, HttpStatusCode.NotFound);
            await outsider.DeleteAsync($"/api/teams/{team}/projects/{projectId}", HttpStatusCode.NotFound);
        }

        var list = await owner.GetAsync($"/api/teams/{teamId}/projects", HttpStatusCode.OK);
        Assert.Equal("P", Assert.Single(list.GetProperty("projects").EnumerateArray()).Id("name"));
    }

    [Fact]
    public async Task LastMemberLeaving_DeletesTheTeamWithItsProjectsMonitorsAndChecks()
    {
        using var client = fixture.CreateClientForNewUser();
        var team = await client.PostAsync("/api/teams", new { name = "Doomed" }, HttpStatusCode.Created);
        var teamId = team.Id("teamId");
        var userId = team.GetProperty("members")[0].Id("userId");
        var projectId = (await client.PostAsync($"/api/teams/{teamId}/projects", new { name = "P" }, HttpStatusCode.Created)).Id("projectId");
        var monitor = await client.CreateMonitorAsync(teamId, ApiTestExtensions.MonitorBody(url: "http://127.0.0.1/", projectId: projectId));
        await client.PostAsync($"/api/teams/{teamId}/monitors/{monitor.Id("monitorId")}/check-now", null, HttpStatusCode.OK);

        await client.DeleteAsync($"/api/teams/{teamId}/members/{userId}", HttpStatusCode.NoContent);

        await client.GetAsync($"/api/teams/{teamId}", HttpStatusCode.NotFound);
    }
}
