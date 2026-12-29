using System.CommandLine;
using System.Text.Json.Nodes;

namespace Yuzuy.Cli.Commands;

internal static class StatusCommand
{
    public static Command Create(CommandContext context)
    {
        var exitCode = new Option<bool>("--exit-code")
        {
            Description = $"Exit with {ExitCodes.Unhealthy} when something is down or degraded."
        };
        return context.Command("status", "Show the team's health: what is down or degraded, and open incidents.", [exitCode], async run =>
        {
            var monitors = (await run.Api.GetAsync("monitors", run.Ct)).Items("monitors");
            var heartbeats = (await run.Api.GetAsync("heartbeats", run.Ct)).Items("heartbeats");
            var incidents = (await run.Api.GetAsync("incidents?status=open", run.Ct)).Items("incidents");
            var all = monitors.Concat(heartbeats).ToList();
            var unhealthy = all.Where(i => IsUnhealthy(i.Text("status"))).ToList();

            var result = new JsonObject
            {
                ["healthy"] = unhealthy.Count == 0,
                ["counts"] = new JsonObject(all.CountBy(i => i.Text("status"))
                    .OrderBy(c => c.Key, StringComparer.Ordinal)
                    .Select(c => KeyValuePair.Create(c.Key, (JsonNode?)c.Value))),
                ["unhealthy"] = new JsonArray([.. unhealthy.Select(i => i.DeepClone())]),
                ["openIncidents"] = new JsonArray([.. incidents.Select(i => i.DeepClone())])
            };
            run.Output.Write(result, () =>
            {
                var team = all.Count == 0
                    ? "No monitors yet."
                    : string.Join(", ", all.CountBy(i => i.Text("status")).OrderBy(c => c.Key, StringComparer.Ordinal)
                        .Select(c => $"{c.Value} {c.Key}"));
                run.Output.Line(team);
                if (incidents.Count > 0)
                {
                    run.Output.Line();
                    IncidentCommands.WriteTable(run.Output, incidents);
                }
            });
            return run.Args.GetValue(exitCode) && unhealthy.Count > 0 ? ExitCodes.Unhealthy : ExitCodes.Ok;
        });
    }

    public static bool IsUnhealthy(string status) => status is "down" or "degraded";
}
