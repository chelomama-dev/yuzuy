using System.CommandLine;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Yuzuy.Cli.Commands;

internal static class Inputs
{
    /// <summary>An option such as <c>5m</c> or <c>1d</c>, in seconds. Null when it isn't given.</summary>
    public static Option<double?> Duration(string name, string description) => new(name)
    {
        Description = description,
        HelpName = "duration",
        CustomParser = result =>
        {
            if (TryParseSeconds(result.Tokens[0].Value, out var seconds))
            {
                return seconds;
            }

            result.AddError($"{name} must be a number with a unit: 500ms, 30s, 5m, 2h or 1d.");
            return null;
        }
    };

    public static bool TryParseSeconds(string text, out double seconds)
    {
        seconds = 0;
        (string Unit, double Seconds)[] units = [("ms", 0.001), ("s", 1), ("m", 60), ("h", 3600), ("d", 86400)];
        foreach (var (unit, factor) in units)
        {
            // Up to eight digits, so it always fits in an int. The API has the real limits.
            if (text.EndsWith(unit, StringComparison.Ordinal)
                && text.Length - unit.Length is > 0 and <= 8
                && int.TryParse(text.AsSpan(..^unit.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var amount)
                && amount * factor <= int.MaxValue)
            {
                seconds = amount * factor;
                return true;
            }
        }

        return false;
    }

    public static int Whole(double seconds, string option) => seconds % 1 == 0
        ? (int)seconds
        : throw new CliException(ExitCodes.Usage, $"{option} must be a whole number of seconds.");

    public static int Milliseconds(double seconds, string option) => seconds <= 86400
        ? (int)Math.Round(seconds * 1000)
        : throw new CliException(ExitCodes.Usage, $"{option} is too long.");

    public static async Task<string> ReadFileAsync(CliHost host, string path, CancellationToken ct)
    {
        try
        {
            return path == "-" ? await host.In.ReadToEndAsync(ct) : await File.ReadAllTextAsync(path, ct);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new CliException(ExitCodes.Usage, $"Could not read {path}: {e.Message}");
        }
    }

    public static async Task<JsonObject> ReadJsonAsync(CliHost host, string path, CancellationToken ct)
    {
        try
        {
            return JsonNode.Parse(await ReadFileAsync(host, path, ct)) as JsonObject
                ?? throw new CliException(ExitCodes.Usage, "--file must contain a JSON object.");
        }
        catch (JsonException e)
        {
            throw new CliException(ExitCodes.Usage, $"--file is not valid JSON: {e.Message}");
        }
    }

    /// <summary>Sets <c>projectId</c> from <c>--project</c>. An empty value means no project.</summary>
    public static async Task SetProjectAsync(CommandRun run, Option<string?> option, JsonObject body)
    {
        if (run.Args.GetValue(option) is { } reference)
        {
            body["projectId"] = reference.Length == 0
                ? null
                : (await run.ResolveAsync("projects", "projectId", reference)).Id;
        }
    }
}
