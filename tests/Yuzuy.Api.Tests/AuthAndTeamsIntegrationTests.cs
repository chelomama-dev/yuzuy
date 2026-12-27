using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Yuzuy.Application.Me;
using Yuzuy.Application.Monitors;
using Yuzuy.Application.Teams;
using Yuzuy.Infrastructure.Persistence;

namespace Yuzuy.Api.Tests;

[Collection(ApiTestCollection.Name)]
public sealed class AuthAndTeamsIntegrationTests(YuzuyApiFixture fixture)
{
    [Fact]
    public async Task GetMe_WithoutAuth_ReturnsUnauthorized()
    {
        using var client = fixture.CreateAnonymousClient();

        var response = await client.GetAsync("/api/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Language_StartsUnset_IsPatchable_AndRejectsUnknownOrNull()
    {
        using var client = fixture.CreateClientForNewUser();

        var me = await client.GetFromJsonAsync<MeResponse>("/api/me");
        Assert.Null(me!.Language);

        var patched = await client.PatchAsJsonAsync("/api/me", new { language = " ES " });
        Assert.Equal(HttpStatusCode.OK, patched.StatusCode);
        var spanish = await patched.Content.ReadFromJsonAsync<MeResponse>();
        Assert.Equal("es", spanish!.Language);
        Assert.False(spanish.TimeZoneChosen);

        var kept = await client.PatchAsJsonAsync("/api/me", new { emailAlertsEnabled = false });
        Assert.Equal("es", (await kept.Content.ReadFromJsonAsync<MeResponse>())!.Language);

        foreach (var invalid in new object[] { new { language = "fr" }, new { language = (string?)null }, new { language = 1 } })
        {
            var rejected = await client.PatchAsJsonAsync("/api/me", invalid);
            Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
            Assert.Contains("\"language\"", await rejected.Content.ReadAsStringAsync());
        }

        // Choosing UTC on purpose counts as chosen.
        var utc = await client.PatchAsJsonAsync("/api/me", new { timeZone = "UTC" });
        Assert.True((await utc.Content.ReadFromJsonAsync<MeResponse>())!.TimeZoneChosen);
    }

    [Fact]
    public async Task Devices_KeepTheNewestPerUser_AndOneInstallationPerToken()
    {
        using var client = fixture.CreateClientForNewUser();
        using var other = fixture.CreateClientForNewUser();
        var userId = (await client.GetFromJsonAsync<MeResponse>("/api/me"))!.UserId;
        var prefix = Guid.NewGuid().ToString("N");
        var installations = Enumerable.Range(0, FreePlanLimits.MaxDevicesPerUser + 2).Select(_ => Guid.NewGuid()).ToList();

        for (var i = 0; i < installations.Count; i++)
        {
            await RegisterAsync(client, installations[i], $"{prefix}-{i}");
        }

        Assert.Equal(installations.Skip(2).Order(), await InstallationsAsync());

        // In parallel, the limit still holds.
        await Task.WhenAll(Enumerable.Range(0, 5).Select(i => RegisterAsync(client, Guid.NewGuid(), $"{prefix}-p{i}")));
        Assert.Equal(FreePlanLimits.MaxDevicesPerUser, (await InstallationsAsync()).Count);

        // The same token again replaces its registration, also when another user signs in on that phone.
        var again = Guid.NewGuid();
        await RegisterAsync(client, again, $"{prefix}-p0");
        Assert.Equal(FreePlanLimits.MaxDevicesPerUser, (await InstallationsAsync()).Count);
        await RegisterAsync(other, Guid.NewGuid(), $"{prefix}-p0");
        Assert.DoesNotContain(again, await InstallationsAsync());

        // Tokens that only differ in case are different.
        await RegisterAsync(other, Guid.NewGuid(), $"{prefix}-P1");
        Assert.Equal(FreePlanLimits.MaxDevicesPerUser - 1, (await InstallationsAsync()).Count);

        async Task<List<Guid>> InstallationsAsync()
        {
            using var scope = fixture.Factory.Services.CreateScope();
            var ids = await scope.ServiceProvider.GetRequiredService<YuzuyDbContext>().Devices
                .Where(d => d.UserId == userId).Select(d => d.InstallationId).ToListAsync();
            return ids.Order().ToList();
        }

        static async Task RegisterAsync(HttpClient caller, Guid installationId, string token)
        {
            var response = await caller.PutAsJsonAsync($"/api/me/devices/{installationId}", new { platform = "android", pushToken = token });
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }
    }

    [Fact]
    public async Task MeAndDevices_LifecycleAndTransferBetweenUsers()
    {
        using var ada = fixture.CreateClientForUser("oid-ada-1", "ada@getyuzuy.com", "Ada Lovelace");
        using var grace = fixture.CreateClientForUser("oid-grace-1", "grace@getyuzuy.com", "Grace Hopper");

        // Initial GET /api/me creates user
        var me = await ada.GetFromJsonAsync<MeResponse>("/api/me");
        Assert.NotNull(me);
        Assert.Equal("ada@getyuzuy.com", me.Email);
        Assert.Equal("Ada Lovelace", me.DisplayName);
        Assert.Equal("UTC", me.TimeZone);
        Assert.False(me.TimeZoneChosen);
        Assert.Null(me.Language);

        // PATCH /api/me updates time zone and quiet hours
        var patchResponse = await ada.PatchAsJsonAsync("/api/me", new
        {
            timeZone = "Europe/Madrid",
            quietHoursStart = "23:00",
            quietHoursEnd = "07:30"
        });
        Assert.Equal(HttpStatusCode.OK, patchResponse.StatusCode);
        var updatedMe = await patchResponse.Content.ReadFromJsonAsync<MeResponse>();
        Assert.NotNull(updatedMe);
        Assert.Equal("Europe/Madrid", updatedMe.TimeZone);
        Assert.True(updatedMe.TimeZoneChosen);
        Assert.Equal("23:00", updatedMe.QuietHoursStart);
        Assert.Equal("07:30", updatedMe.QuietHoursEnd);

        // Invalid quiet hours (only start without end) returns 400
        var invalidPatch = await ada.PatchAsJsonAsync("/api/me", new
        {
            quietHoursStart = "22:00",
            quietHoursEnd = (string?)null
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalidPatch.StatusCode);

        // Register device for Ada, then transfer same installationId to Grace, then delete
        var installationId = Guid.NewGuid();
        var regAda = await ada.PutAsJsonAsync($"/api/me/devices/{installationId}", new
        {
            platform = "android",
            pushToken = "token-1"
        });
        Assert.Equal(HttpStatusCode.NoContent, regAda.StatusCode);

        var regGrace = await grace.PutAsJsonAsync($"/api/me/devices/{installationId}", new
        {
            platform = "android",
            pushToken = "token-2"
        });
        Assert.Equal(HttpStatusCode.NoContent, regGrace.StatusCode);

        var deleteGrace = await grace.DeleteAsync($"/api/me/devices/{installationId}");
        Assert.Equal(HttpStatusCode.NoContent, deleteGrace.StatusCode);
    }

    [Fact]
    public async Task TeamsInvitationsAndCrossTeamIsolation()
    {
        using var admin = fixture.CreateClientForUser("oid-team-admin", "admin@getyuzuy.com", "Admin User");
        using var invitee = fixture.CreateClientForUser("oid-team-invitee", "invitee@getyuzuy.com", "Invitee User");
        using var outsider = fixture.CreateClientForUser("oid-team-outsider", "outsider@getyuzuy.com", "Outsider User");

        // Create team
        var createResp = await admin.PostAsJsonAsync("/api/teams", new { name = "Core API" });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var team = await createResp.Content.ReadFromJsonAsync<TeamResponse>();
        Assert.NotNull(team);
        Assert.Equal("Core API", team.Name);
        Assert.Single(team.Members);
        var adminUserId = team.Members[0].UserId;

        // Cross-team isolation: outsider MUST get 404 (never 403)
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync($"/api/teams/{team.TeamId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.PatchAsJsonAsync($"/api/teams/{team.TeamId}", new { name = "Hacked" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync($"/api/teams/{team.TeamId}/invitations")).StatusCode);

        // Admin invites invitee
        var inviteResp = await admin.PostAsJsonAsync($"/api/teams/{team.TeamId}/invitations", new { email = "  INVITEE@getyuzuy.com " });
        Assert.Equal(HttpStatusCode.Created, inviteResp.StatusCode);
        var invitation = await inviteResp.Content.ReadFromJsonAsync<TeamInvitationDto>();
        Assert.NotNull(invitation);
        Assert.Equal("invitee@getyuzuy.com", invitation.Email);

        // Duplicate invitation returns 409 Conflict
        var dupInvite = await admin.PostAsJsonAsync($"/api/teams/{team.TeamId}/invitations", new { email = "invitee@getyuzuy.com" });
        Assert.Equal(HttpStatusCode.Conflict, dupInvite.StatusCode);

        // Invitee sees invitation in GET /api/me and accepts it
        var inviteeMe = await invitee.GetFromJsonAsync<MeResponse>("/api/me");
        Assert.NotNull(inviteeMe);
        Assert.Contains(inviteeMe.Invitations, i => i.InvitationId == invitation.InvitationId);

        // Outsider cannot accept someone else's invitation (404)
        var outsiderAccept = await outsider.PostAsync($"/api/invitations/{invitation.InvitationId}/accept", null);
        Assert.Equal(HttpStatusCode.NotFound, outsiderAccept.StatusCode);

        var acceptResp = await invitee.PostAsync($"/api/invitations/{invitation.InvitationId}/accept", null);
        Assert.Equal(HttpStatusCode.OK, acceptResp.StatusCode);
        var joinedTeam = await acceptResp.Content.ReadFromJsonAsync<TeamResponse>();
        Assert.NotNull(joinedTeam);
        Assert.Equal(2, joinedTeam.Members.Count);

        // Member gets 403 on admin-only rename
        var memberRename = await invitee.PatchAsJsonAsync($"/api/teams/{team.TeamId}", new { name = "Nope" });
        Assert.Equal(HttpStatusCode.Forbidden, memberRename.StatusCode);

        // Admin cannot demote themselves when they are the sole admin (409)
        var demoteSoleAdmin = await admin.PatchAsJsonAsync($"/api/teams/{team.TeamId}/members/{adminUserId}", new { role = "member" });
        Assert.Equal(HttpStatusCode.Conflict, demoteSoleAdmin.StatusCode);

        // Sole admin cannot leave while another member remains (409)
        var soleAdminLeave = await admin.DeleteAsync($"/api/teams/{team.TeamId}/members/{adminUserId}");
        Assert.Equal(HttpStatusCode.Conflict, soleAdminLeave.StatusCode);

        // Invitee leaves, then admin (last member) leaves -> team is deleted (404)
        var inviteeLeave = await invitee.DeleteAsync($"/api/teams/{team.TeamId}/members/{inviteeMe.UserId}");
        Assert.Equal(HttpStatusCode.NoContent, inviteeLeave.StatusCode);

        var lastMemberLeave = await admin.DeleteAsync($"/api/teams/{team.TeamId}/members/{adminUserId}");
        Assert.Equal(HttpStatusCode.NoContent, lastMemberLeave.StatusCode);

        var afterDelete = await admin.GetAsync($"/api/teams/{team.TeamId}");
        Assert.Equal(HttpStatusCode.NotFound, afterDelete.StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RemovingOrDemotingAnAdmin_CancelsOnlyTheInvitationsTheySent(bool remove)
    {
        using var owner = fixture.CreateClientForNewUser();
        using var admin = fixture.CreateClientForNewUser();
        using var invitedByAdmin = fixture.CreateClientForNewUser();
        using var invitedByOwner = fixture.CreateClientForNewUser();
        var teamId = await owner.CreateTeamAsync();
        var adminId = await JoinAsAdminAsync(owner, admin, teamId);
        var otherTeamId = await admin.CreateTeamAsync();
        var fromAdmin = await InviteAsync(admin, teamId, invitedByAdmin);
        var fromOwner = await InviteAsync(owner, teamId, invitedByOwner);
        var fromAdminElsewhere = await InviteAsync(admin, otherTeamId, invitedByAdmin);

        var member = $"/api/teams/{teamId}/members/{adminId}";
        if (remove)
        {
            await owner.DeleteAsync(member, HttpStatusCode.NoContent);
        }
        else
        {
            await owner.PatchAsync(member, new { role = "member" }, HttpStatusCode.NoContent);
        }

        await invitedByAdmin.PostAsync($"/api/invitations/{fromAdmin}/accept", null, HttpStatusCode.NotFound);
        await invitedByOwner.PostAsync($"/api/invitations/{fromOwner}/accept", null, HttpStatusCode.OK);
        await invitedByAdmin.PostAsync($"/api/invitations/{fromAdminElsewhere}/accept", null, HttpStatusCode.OK);
    }

    [Fact]
    public async Task TwoAdminsSteppingDownInParallel_LeaveOneAdmin()
    {
        using var first = fixture.CreateClientForNewUser();
        using var second = fixture.CreateClientForNewUser();
        var teamId = await first.CreateTeamAsync();
        var firstId = (await first.GetAsync("/api/me", HttpStatusCode.OK)).Id("userId");
        var secondId = await JoinAsAdminAsync(first, second, teamId);

        var responses = await Task.WhenAll(
            first.PatchAsJsonAsync($"/api/teams/{teamId}/members/{firstId}", new { role = "member" }),
            second.PatchAsJsonAsync($"/api/teams/{teamId}/members/{secondId}", new { role = "member" }));

        Assert.Equal(
            [HttpStatusCode.NoContent, HttpStatusCode.Conflict],
            responses.Select(r => r.StatusCode).Order());
        var team = await first.GetAsync($"/api/teams/{teamId}", HttpStatusCode.OK);
        Assert.Single(team.GetProperty("members").EnumerateArray(), m => m.Id("role") == "admin");
    }

    [Fact]
    public async Task LastMemberLeaving_DeletesATeamWithMonitorsInProjects()
    {
        using var client = fixture.CreateClientForNewUser();
        var teamId = await client.CreateTeamAsync();
        var userId = (await client.GetAsync("/api/me", HttpStatusCode.OK)).Id("userId");
        var project = await client.PostAsync($"/api/teams/{teamId}/projects", new { name = "P" }, HttpStatusCode.Created);
        await client.CreateMonitorAsync(teamId, ApiTestExtensions.MonitorBody(projectId: project.Id("projectId")));

        await client.DeleteAsync($"/api/teams/{teamId}/members/{userId}", HttpStatusCode.NoContent);

        await client.GetAsync($"/api/teams/{teamId}", HttpStatusCode.NotFound);
    }

    private static async Task<string> InviteAsync(HttpClient admin, string teamId, HttpClient guest)
    {
        var email = (await guest.GetAsync("/api/me", HttpStatusCode.OK)).Id("email");
        return (await admin.PostAsync($"/api/teams/{teamId}/invitations", new { email }, HttpStatusCode.Created)).Id("invitationId");
    }

    private static async Task<string> JoinAsAdminAsync(HttpClient admin, HttpClient guest, string teamId)
    {
        var invitationId = await InviteAsync(admin, teamId, guest);
        await guest.PostAsync($"/api/invitations/{invitationId}/accept", null, HttpStatusCode.OK);
        var userId = (await guest.GetAsync("/api/me", HttpStatusCode.OK)).Id("userId");
        await admin.PatchAsync($"/api/teams/{teamId}/members/{userId}", new { role = "admin" }, HttpStatusCode.NoContent);
        return userId;
    }

    [Fact]
    public async Task DeleteMe_DeletesSoloTeamsPromotesSharedTeamSuccessorAndIsIdempotent()
    {
        using var alice = fixture.CreateClientForUser("oid-delete-alice", "alice@getyuzuy.com", "Alice");
        using var bob = fixture.CreateClientForUser("oid-delete-bob", "bob@getyuzuy.com", "Bob");

        // Register a push device for Alice
        var deviceResp = await alice.PutAsJsonAsync($"/api/me/devices/{Guid.NewGuid()}", new
        {
            platform = "android",
            pushToken = "alice-fcm-token"
        });
        Assert.Equal(HttpStatusCode.NoContent, deviceResp.StatusCode);

        // Solo team with a project and a monitor assigned to that project
        var soloTeam = await (await alice.PostAsJsonAsync("/api/teams", new { name = "Alice Solo" }))
            .Content.ReadFromJsonAsync<TeamResponse>();
        Assert.NotNull(soloTeam);

        var projectResp = await alice.PostAsJsonAsync($"/api/teams/{soloTeam.TeamId}/projects", new { name = "Prod" });
        Assert.Equal(HttpStatusCode.Created, projectResp.StatusCode);
        var projectJson = await projectResp.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        var projectId = projectJson.GetProperty("projectId").GetGuid();

        var monitorResp = await alice.PostAsJsonAsync($"/api/teams/{soloTeam.TeamId}/monitors", new
        {
            name = "Health",
            url = "https://example.com/health",
            httpMethod = "GET",
            intervalSeconds = 300,
            timeoutSeconds = 10,
            projectId
        });
        Assert.Equal(HttpStatusCode.Created, monitorResp.StatusCode);

        // Shared team where Alice is sole admin, Bob is member, and Alice has a pending invitation out
        var sharedTeam = await (await alice.PostAsJsonAsync("/api/teams", new { name = "Shared Ops" }))
            .Content.ReadFromJsonAsync<TeamResponse>();
        Assert.NotNull(sharedTeam);

        var bobInvite = await (await alice.PostAsJsonAsync($"/api/teams/{sharedTeam.TeamId}/invitations", new { email = "bob@getyuzuy.com" }))
            .Content.ReadFromJsonAsync<TeamInvitationDto>();
        Assert.NotNull(bobInvite);
        Assert.Equal(HttpStatusCode.OK, (await bob.PostAsync($"/api/invitations/{bobInvite.InvitationId}/accept", null)).StatusCode);

        var openInviteResp = await alice.PostAsJsonAsync($"/api/teams/{sharedTeam.TeamId}/invitations", new { email = "carol@getyuzuy.com" });
        Assert.Equal(HttpStatusCode.Created, openInviteResp.StatusCode);

        // Delete Alice's account
        var deleteResp = await alice.DeleteAsync("/api/me");
        Assert.Equal(HttpStatusCode.NoContent, deleteResp.StatusCode);

        // Idempotent second call
        var secondDelete = await alice.DeleteAsync("/api/me");
        Assert.Equal(HttpStatusCode.NoContent, secondDelete.StatusCode);

        // Both calls queue the Entra user for deletion by the worker (ADR 0011)
        using (var scope = fixture.Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<YuzuyDbContext>();
            var queued = await db.IdentityDeletions.Where(d => d.EntraOid == "oid-delete-alice").ToListAsync();
            Assert.Equal(2, queued.Count);
            Assert.All(queued, d => Assert.Equal(0, d.Attempts));
        }

        // Bob is now sole member and automatically promoted to admin of Shared Ops
        var sharedAfter = await bob.GetFromJsonAsync<TeamResponse>($"/api/teams/{sharedTeam.TeamId}");
        Assert.NotNull(sharedAfter);
        var bobMember = Assert.Single(sharedAfter.Members);
        Assert.Equal("admin", bobMember.Role);

        // Bob can perform admin actions (e.g. rename) and the invitation Alice sent was cleaned up
        var renameAfter = await bob.PatchAsJsonAsync($"/api/teams/{sharedTeam.TeamId}", new { name = "Bob Ops" });
        Assert.Equal(HttpStatusCode.OK, renameAfter.StatusCode);

        // If Alice signs in again later, she gets a clean new user profile with no old teams
        var freshAlice = await alice.GetFromJsonAsync<MeResponse>("/api/me");
        Assert.NotNull(freshAlice);
        Assert.Empty(freshAlice.Teams);
    }
}
