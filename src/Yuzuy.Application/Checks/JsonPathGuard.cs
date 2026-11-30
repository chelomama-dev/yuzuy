using System.Diagnostics.CodeAnalysis;
using Json.Path;

namespace Yuzuy.Application.Checks;

/// <summary>
/// Accepts only JSONPath expressions whose evaluation cost stays bounded. Both the expression and the document
/// come from users, and evaluation can't be cancelled, so the constructs that multiply work are refused:
/// unions, more than two descendant segments, root references inside filters, and the RFC 9535
/// <c>match</c>/<c>search</c> functions (regular expressions without a timeout).
/// </summary>
public static class JsonPathGuard
{
    public const int MaxLength = 512;
    private const int MaxDescendantSegments = 2;

    public static bool IsSupported(string? expression) => TryParse(expression, out _);

    public static bool TryParse(string? expression, [NotNullWhen(true)] out JsonPath? path)
    {
        path = null;
        if (string.IsNullOrWhiteSpace(expression) || expression.Length > MaxLength || expression.Contains(','))
        {
            return false;
        }

        if (expression.Split("..").Length - 1 > MaxDescendantSegments)
        {
            return false;
        }

        if (expression.Contains('?') && expression.IndexOf('$', 1) >= 0)
        {
            return false;
        }

        return JsonPath.TryParse(expression, out path);
    }
}
