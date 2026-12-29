using System.CommandLine;
using System.Text.Json.Nodes;

namespace Yuzuy.Cli.Commands;

internal static class ProjectCommands
{
    public static Command Create(CommandContext context)
    {
        var project = new Argument<string>("project") { Description = "Project id or name." };
        var name = new Argument<string>("name") { Description = "Name for the project." };

        return CommandContext.Group("projects", "Group monitors by project.",
            context.Command("list", "List the team's projects.", [], async run =>
            {
                var result = await run.Api.GetAsync("projects", run.Ct);
                run.Output.Write(result, () => run.Output.Table(
                    ["ID", "NAME", "MONITORS", "HEARTBEATS"],
                    result.Items("projects").Select(p => new[]
                    {
                        p.Text("projectId"), p.Text("name"), p.Text("monitorCount"), p.Text("heartbeatCount")
                    }),
                    "No projects."));
                return ExitCodes.Ok;
            }),
            context.Command("create", "Create a project.", [name], async run =>
            {
                var created = await run.Api.TeamAsync(
                    HttpMethod.Post, "projects", new JsonObject { ["name"] = run.Args.GetValue(name) }, run.Ct);
                run.Output.Write(created, () => run.Output.Line($"Created {created.Text("name")} ({created.Text("projectId")})"));
                return ExitCodes.Ok;
            }),
            context.Command("rename", "Rename a project.", [project, name], async run =>
            {
                var (id, _) = await run.ResolveAsync("projects", "projectId", run.Args.GetValue(project)!);
                var renamed = await run.Api.TeamAsync(
                    HttpMethod.Patch, $"projects/{id}", new JsonObject { ["name"] = run.Args.GetValue(name) }, run.Ct);
                run.Output.Write(renamed, () => run.Output.Line($"Renamed to {renamed.Text("name")}"));
                return ExitCodes.Ok;
            }),
            context.Command("delete", "Delete a project. Its monitors stay, without a project.", [project, CommandContext.Yes], async run =>
            {
                var (id, projectName) = await run.ResolveAsync("projects", "projectId", run.Args.GetValue(project)!);
                run.Confirm($"Delete the project '{projectName}'?");
                await run.Api.TeamAsync(HttpMethod.Delete, $"projects/{id}", null, run.Ct);
                run.Output.Write(new JsonObject { ["deleted"] = id }, () => run.Output.Line($"Deleted {projectName}"));
                return ExitCodes.Ok;
            }));
    }
}
