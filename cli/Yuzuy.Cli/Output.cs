using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Yuzuy.Cli;

/// <summary>Results go to stdout; everything else (errors, prompts, notes) to stderr, so stdout can always be piped.</summary>
internal sealed class Output(TextWriter output, TextWriter error, bool json)
{
    private static readonly JsonWriterOptions Indented = new()
    {
        Indented = true,
        // Readable accents. The output is JSON for a terminal or a program, never HTML.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public bool Json { get; } = json;

    public void WriteJson(JsonNode node) => output.WriteLine(ToText(node));

    /// <summary>The API's JSON with <c>--json</c>, otherwise what <paramref name="text"/> writes.</summary>
    public void Write(JsonNode node, Action text)
    {
        if (Json)
        {
            WriteJson(node);
        }
        else
        {
            text();
        }
    }

    public void Line(string text = "") => output.WriteLine(Clean(text));

    public void Note(string text) => error.WriteLine(Clean(text));

    public void Prompt(string text)
    {
        error.Write(Clean(text));
        error.Flush();
    }

    public void Fields(params (string Name, string Value)[] fields)
    {
        var width = fields.Max(f => f.Name.Length) + 2;
        foreach (var (name, value) in fields)
        {
            Line((name + ":").PadRight(width) + (value.Length == 0 ? "-" : value));
        }
    }

    public void Table(string[] headers, IEnumerable<string[]> rows, string empty)
    {
        var cells = rows.Select(row => row.Select(cell => cell.Length == 0 ? "-" : Clean(cell)).ToArray()).ToList();
        if (cells.Count == 0)
        {
            Note(empty);
            return;
        }

        var widths = headers.Select((h, i) => Math.Max(h.Length, cells.Max(row => row[i].Length))).ToArray();
        foreach (var row in cells.Prepend(headers))
        {
            output.WriteLine(string.Join("  ", row.Select((cell, i) => cell.PadRight(widths[i]))).TrimEnd());
        }
    }

    public void Failure(CliException e)
    {
        if (!Json)
        {
            Note($"Error: {e.Message}");
            return;
        }

        error.WriteLine(ToText(new JsonObject
        {
            ["error"] = new JsonObject
            {
                ["exitCode"] = e.ExitCode,
                ["httpStatus"] = e.HttpStatus,
                ["message"] = e.Message
            }
        }));
    }

    public static string Time(JsonNode node, string property) =>
        DateTimeOffset.TryParse(node.Text(property), CultureInfo.InvariantCulture, out var time)
            ? time.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss'Z'", CultureInfo.InvariantCulture)
            : string.Empty;

    public static string Unit(JsonNode node, string property, string unit) =>
        node.Text(property) is { Length: > 0 } value ? value + unit : string.Empty;

    /// <summary>Names, errors and bodies come from other people and servers: they must not control the terminal.</summary>
    private static string Clean(string text) =>
        text.Any(c => char.IsControl(c) && c is not ('\n' or '\t'))
            ? string.Concat(text.Select(c => char.IsControl(c) && c is not ('\n' or '\t') ? '\uFFFD' : c))
            : text;

    private static string ToText(JsonNode node)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, Indented))
        {
            node.WriteTo(writer);
        }

        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }
}
