using System.CommandLine;
using System.Text.Json.Nodes;

namespace Yuzuy.Cli.Commands;

internal static class IncidentCommands
{
    public static Command Create(CommandContext context)
    {
        var id = new Argument<Guid>("id") { Description = "Incident id." };
        var status = new Option<string?>("--status") { Description = "Only 'open' or 'resolved' ones." };
        status.AcceptOnlyFromAmong("open", "resolved");
        var monitor = new Option<string?>("--monitor") { Description = "Only those of this monitor (id or name)." };
        var limit = new Option<int?>("--limit") { Description = "How many, newest first (1-100)." };

        return CommandContext.Group("incidents", "See and acknowledge incidents.",
            context.Command("list", "List incidents, newest first.", [status, monitor, limit], async run =>
            {
                List<string> query = [];
                if (run.Args.GetValue(status) is { } wanted)
                {
                    query.Add($"status={wanted}");
                }

                if (run.Args.GetValue(monitor) is { } reference)
                {
                    query.Add($"monitorId={(await run.ResolveAsync("monitors", "monitorId", reference)).Id}");
                }

                if (run.Args.GetValue(limit) is { } max)
                {
                    query.Add($"limit={max}");
                }

                var result = await run.Api.GetAsync($"incidents?{string.Join('&', query)}", run.Ct);
                run.Output.Write(result, () => WriteTable(run.Output, result.Items("incidents")));
                return ExitCodes.Ok;
            }),
            context.Command("get", "Show why it failed, with the last good response and the failed one.", [id], async run =>
            {
                var incident = await run.Api.GetAsync($"incidents/{run.Args.GetValue(id)}", run.Ct);
                run.Output.Write(incident, () => WriteDetail(run.Output, incident));
                return ExitCodes.Ok;
            }),
            context.Command("ack", "Acknowledge an incident, so the team knows someone is on it.", [id], async run =>
            {
                var incident = await run.Api.TeamAsync(
                    HttpMethod.Post, $"incidents/{run.Args.GetValue(id)}/acknowledge", null, run.Ct);
                run.Output.Write(incident, () => run.Output.Line($"Acknowledged: {incident.Text("monitorName")}"));
                return ExitCodes.Ok;
            }));
    }

    public static void WriteTable(Output output, IEnumerable<JsonObject> incidents) => output.Table(
        ["ID", "MONITOR", "STATUS", "SEVERITY", "STARTED", "ACK", "ERROR"],
        incidents.Select(i => new[]
        {
            i.Text("incidentId"),
            i.Text("monitorName"),
            i.Text("status"),
            i.Text("severity"),
            Output.Time(i, "startedAt"),
            i["acknowledgedAt"] is null ? "no" : "yes",
            i.Text("errorSummary").ReplaceLineEndings(" ")
        }),
        "No incidents.");

    private static void WriteDetail(Output output, JsonObject incident)
    {
        output.Fields(
            ("Monitor", incident.Text("monitorName")),
            ("URL", incident.Text("monitorUrl")),
            ("Status", incident.Text("status")),
            ("Severity", incident.Text("severity")),
            ("Started", Output.Time(incident, "startedAt")),
            ("Resolved", Output.Time(incident, "resolvedAt")),
            ("Acknowledged", Output.Time(incident, "acknowledgedAt")),
            ("Error", incident.Text("errorSummary")));
        WriteSnapshot(output, "Last OK response", incident["lastOkSnapshot"]);
        WriteSnapshot(output, "Failed response", incident["failureSnapshot"]);
    }

    private static void WriteSnapshot(Output output, string title, JsonNode? snapshot)
    {
        if (snapshot is null)
        {
            return;
        }

        output.Line();
        output.Line($"--- {title}: HTTP {snapshot.Text("httpStatusCode")} at {Output.Time(snapshot, "capturedAt")}");
        output.Line(snapshot.Text("body") + (snapshot.Flag("bodyTruncated") ? "\n[truncated]" : string.Empty));
    }
}
