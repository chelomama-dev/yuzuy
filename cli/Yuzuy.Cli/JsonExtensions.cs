using System.Text.Json.Nodes;

namespace Yuzuy.Cli;

internal static class JsonExtensions
{
    /// <summary>The property as text, or empty when it is missing or null.</summary>
    public static string Text(this JsonNode node, string property) => node[property]?.ToString() ?? string.Empty;

    public static IReadOnlyList<JsonObject> Items(this JsonNode node, string property) =>
        node[property] is JsonArray items ? [.. items.OfType<JsonObject>()] : [];

    public static bool Flag(this JsonNode node, string property) => node[property] is JsonValue v && v.TryGetValue(out bool b) && b;
}
