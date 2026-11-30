using Yuzuy.Application.Projects;

namespace Yuzuy.Api.Endpoints;

public static class ProjectEndpoints
{
    public sealed record ProjectNameBody(string? Name);

    /// <summary>Expects a <c>/teams/{teamId}</c> group behind <see cref="TeamMembershipFilter"/>.</summary>
    public static RouteGroupBuilder MapProjectEndpoints(this RouteGroupBuilder team)
    {
        team.MapGet("/projects", async (Guid teamId, ListProjectsHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.HandleAsync(teamId, ct)));

        team.MapPost("/projects", async (
            Guid teamId,
            ProjectNameBody body,
            CreateProjectHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(teamId, body.Name, ct);
            return result.IsSuccess
                ? Results.Created($"/api/teams/{teamId}/projects/{result.Value!.ProjectId}", result.Value)
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        team.MapPatch("/projects/{projectId:guid}", async (
            Guid teamId,
            Guid projectId,
            ProjectNameBody body,
            RenameProjectHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(teamId, projectId, body.Name, ct);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        team.MapDelete("/projects/{projectId:guid}", async (
            Guid teamId,
            Guid projectId,
            DeleteProjectHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(teamId, projectId, ct);
            return result.IsSuccess
                ? Results.NoContent()
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        return team;
    }
}
