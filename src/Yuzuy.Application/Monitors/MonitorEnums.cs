using System.Text.Json;

namespace Yuzuy.Application.Monitors;

/// <summary>Maps enums to the camelCase names used in <c>docs/api.md</c>.</summary>
public static class MonitorEnums
{
    public static string ToApi<TEnum>(TEnum value) where TEnum : struct, Enum =>
        JsonNamingPolicy.CamelCase.ConvertName(value.ToString());

    public static bool TryParse<TEnum>(string? text, out TEnum value) where TEnum : struct, Enum
    {
        foreach (var candidate in Enum.GetValues<TEnum>())
        {
            if (string.Equals(ToApi(candidate), text, StringComparison.Ordinal))
            {
                value = candidate;
                return true;
            }
        }

        value = default;
        return false;
    }
}
