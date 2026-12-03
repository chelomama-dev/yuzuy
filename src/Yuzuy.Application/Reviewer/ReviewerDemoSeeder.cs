using Yuzuy.Application.Common;
using Yuzuy.Application.Me;
using Yuzuy.Application.Monitors;
using Yuzuy.Application.Projects;
using Yuzuy.Application.Teams;

namespace Yuzuy.Application.Reviewer;

/// <summary>
/// Gives the store-review account a team with sample monitors, so reviewers see real data
/// (ADR 0005). Runs on every reviewer sign-in and does nothing once the account has a team.
/// </summary>
public sealed class ReviewerDemoSeeder(
    UserSyncService userSync,
    ITeamRepository teams,
    CreateTeamHandler createTeam,
    CreateProjectHandler createProject,
    CreateMonitorHandler createMonitor)
{
    public const string TeamName = "Equipo demo";
    public const string ProjectName = "Servicios públicos";

    public async Task EnsureDemoDataAsync(CallerIdentity reviewer, CancellationToken ct)
    {
        var user = await userSync.EnsureUserAsync(reviewer, ct);
        if ((await teams.GetTeamsForUserAsync(user.Id, ct)).Count > 0)
        {
            return;
        }

        var team = Unwrap(await createTeam.HandleAsync(reviewer, TeamName, ct));
        var project = Unwrap(await createProject.HandleAsync(team.TeamId, ProjectName, ct));

        foreach (var monitor in SampleMonitors(project.ProjectId))
        {
            Unwrap(await createMonitor.HandleAsync(team.TeamId, monitor, ct));
        }
    }

    // Public, stable endpoints. The last one always fails, so the demo has an incident to show.
    private static IEnumerable<CreateMonitorRequest> SampleMonitors(Guid projectId) =>
    [
        new()
        {
            ProjectId = projectId,
            Name = "Web de Yuzuy",
            Url = "https://getyuzuy.com",
            HttpMethod = "GET",
            IntervalSeconds = 300,
            TimeoutMs = 10000,
            Assertions =
            [
                new("statusCode", null, "equals", "200", "down"),
                new("maxLatencyMs", null, "lessThanOrEqual", "1500", "degraded"),
                new("minSslDays", null, "greaterThanOrEqual", "14", "degraded")
            ]
        },
        new()
        {
            ProjectId = projectId,
            Name = "httpbin JSON",
            Url = "https://httpbin.org/json",
            HttpMethod = "GET",
            IntervalSeconds = 300,
            TimeoutMs = 10000,
            Assertions =
            [
                new("statusCode", null, "equals", "200", "down"),
                new("jsonPath", "$.slideshow.title", "equals", "Sample Slide Show", "down"),
                new("header", "Content-Type", "contains", "application/json", "degraded")
            ]
        },
        new()
        {
            ProjectId = projectId,
            Name = "Cloudflare trace",
            Url = "https://www.cloudflare.com/cdn-cgi/trace",
            HttpMethod = "GET",
            IntervalSeconds = 300,
            TimeoutMs = 10000,
            Assertions =
            [
                new("statusCode", null, "equals", "200", "down"),
                new("regex", null, "matches", "visit_scheme=https", "down")
            ]
        },
        new()
        {
            ProjectId = projectId,
            Name = "API de ejemplo con fallo",
            Url = "https://httpbin.org/status/503",
            HttpMethod = "GET",
            IntervalSeconds = 600,
            TimeoutMs = 10000,
            Assertions =
            [
                new("statusCode", null, "equals", "200", "down")
            ]
        }
    ];

    private static T Unwrap<T>(Result<T> result) =>
        result.IsSuccess
            ? result.Value!
            : throw new InvalidOperationException($"Reviewer demo seeding failed: {result.Error!.Detail}");
}
