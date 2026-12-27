using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Yuzuy.Application.Monitors;
using Yuzuy.Domain.Monitors;

namespace Yuzuy.Application.Checks;

/// <summary>
/// Turns what happened on the wire into a monitor status. Failure texts never quote the response: an echo
/// endpoint could reflect the monitor's own write-only headers or body back to any team member.
/// </summary>
public static class AssertionEvaluator
{
    /// <summary>Limit of the text kept in the incident.</summary>
    public const int MaxSummaryLength = 1000;

    /// <summary>Limit of the text kept in every check result, which repeats while a monitor fails (ADR 0015).</summary>
    public const int MaxCheckSummaryLength = 120;

    private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan TotalRegexBudget = TimeSpan.FromSeconds(1);

    public static CheckEvaluation Evaluate(
        CheckOutcome outcome,
        IEnumerable<MonitorAssertion> assertions,
        DateTimeOffset nowUtc)
    {
        if (outcome.Error is not null)
        {
            return new CheckEvaluation(MonitorStatus.Down, Truncate(outcome.Error, MaxSummaryLength));
        }

        var status = MonitorStatus.Up;
        var failures = new List<string>();
        var context = new Context(outcome, nowUtc);
        var hasStatusCodeAssertion = false;

        foreach (var assertion in assertions)
        {
            hasStatusCodeAssertion |= assertion.Type == AssertionType.StatusCode;

            var failure = Check(assertion, context);
            if (failure is null)
            {
                continue;
            }

            failures.Add($"{Describe(assertion)} {failure}");
            if (assertion.Severity == AssertionSeverity.Down)
            {
                status = MonitorStatus.Down;
            }
            else if (status == MonitorStatus.Up)
            {
                status = MonitorStatus.Degraded;
            }
        }

        if (!hasStatusCodeAssertion && outcome.HttpStatusCode >= 400)
        {
            status = MonitorStatus.Down;
            failures.Insert(0, $"Unexpected HTTP status {outcome.HttpStatusCode}.");
        }

        return new CheckEvaluation(status, failures.Count == 0 ? null : Truncate(string.Join(' ', failures), MaxSummaryLength));
    }

    /// <summary>Returns null when the assertion holds, or why it doesn't.</summary>
    private static string? Check(MonitorAssertion assertion, Context context)
    {
        try
        {
            return assertion.Type switch
            {
                AssertionType.StatusCode => CheckNumber(assertion, context.Outcome.HttpStatusCode, context),
                AssertionType.MaxLatencyMs => CheckNumber(assertion, context.Outcome.TotalMs, context),
                AssertionType.MinSslDays => CheckNumber(
                    assertion,
                    Monitor.DaysUntil(context.Outcome.SslExpiresAtUtc, context.NowUtc),
                    context),
                AssertionType.Header => CheckHeader(assertion, context),
                AssertionType.JsonPath => CheckJsonPath(assertion, context),
                AssertionType.Regex => CheckRegex(assertion, context),
                _ => "has an unknown type."
            };
        }
        catch (RegexMatchTimeoutException)
        {
            return "timed out.";
        }
        catch (RegexParseException)
        {
            return "has an invalid regular expression.";
        }
    }

    private static string? CheckNumber(MonitorAssertion assertion, int? actual, Context context)
    {
        if (actual is null)
        {
            return "failed: no value was available.";
        }

        var text = actual.Value.ToString(CultureInfo.InvariantCulture);
        return Compare(text, isNumber: true, assertion, context) ? null : $"failed: the actual value was {text}.";
    }

    private static string? CheckHeader(MonitorAssertion assertion, Context context)
    {
        if (assertion.Target is null || !context.Outcome.ResponseHeaders.TryGetValue(assertion.Target, out var value))
        {
            return "failed: the header was not present.";
        }

        return Compare(value, isNumber: false, assertion, context) ? null : "failed.";
    }

    private static string? CheckRegex(MonitorAssertion assertion, Context context)
    {
        var isMatch = context.IsMatch(context.Outcome.ResponseBody, assertion.ExpectedValue ?? string.Empty);
        var mustMatch = assertion.Operator != AssertionOperator.NotEquals;
        return isMatch == mustMatch ? null : "failed.";
    }

    private static string? CheckJsonPath(MonitorAssertion assertion, Context context)
    {
        if (!JsonPathGuard.TryParse(assertion.Target, out var path))
        {
            return "has an invalid or unsupported JSONPath.";
        }

        List<JsonNode?> values;
        try
        {
            values = path.Evaluate(context.GetJson()).Matches.Select(m => m.Value).ToList();
        }
        catch (JsonException)
        {
            return "failed: the response is not valid JSON.";
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            // System.Text.Json reports duplicate property names this way, lazily.
            return "failed: the response could not be evaluated.";
        }

        if (values.Count == 0)
        {
            return "failed: the path matched nothing.";
        }

        bool Holds(JsonNode? node) => Compare(
            ToText(node),
            node?.GetValueKind() == JsonValueKind.Number,
            assertion,
            context);

        // "Not equals" must hold for every match; everything else needs one match that satisfies it.
        var passed = assertion.Operator == AssertionOperator.NotEquals ? values.All(Holds) : values.Any(Holds);
        return passed ? null : "failed.";
    }

    private static string ToText(JsonNode? node) => node?.GetValueKind() switch
    {
        null => "null",
        JsonValueKind.String => node.GetValue<string>(),
        _ => node.ToJsonString()
    };

    private static bool Compare(string actual, bool isNumber, MonitorAssertion assertion, Context context)
    {
        var expected = assertion.ExpectedValue ?? string.Empty;
        return assertion.Operator switch
        {
            AssertionOperator.Exists => true,
            AssertionOperator.Equals => AreEqual(actual, expected, isNumber),
            AssertionOperator.NotEquals => !AreEqual(actual, expected, isNumber),
            AssertionOperator.Contains => actual.Contains(expected, StringComparison.Ordinal),
            AssertionOperator.Matches => context.IsMatch(actual, expected),
            AssertionOperator.LessThanOrEqual => TryNumber(actual, out var a) && TryNumber(expected, out var e) && a <= e,
            AssertionOperator.GreaterThanOrEqual => TryNumber(actual, out var a) && TryNumber(expected, out var e) && a >= e,
            _ => false
        };
    }

    private static bool AreEqual(string actual, string expected, bool isNumber) =>
        string.Equals(actual, expected, StringComparison.Ordinal)
        || (isNumber && TryNumber(actual, out var a) && TryNumber(expected, out var e) && a == e);

    private static bool TryNumber(string text, out decimal value) =>
        decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);

    private static string Describe(MonitorAssertion assertion)
    {
        var type = MonitorEnums.ToApi(assertion.Type);
        var op = MonitorEnums.ToApi(assertion.Operator);
        var parts = new[] { type, assertion.Target, op, assertion.ExpectedValue };
        return string.Join(' ', parts.Where(p => p is not null));
    }

    [return: NotNullIfNotNull(nameof(text))]
    internal static string? Truncate(string? text, int maxLength)
    {
        if (text is null || text.Length <= maxLength)
        {
            return text;
        }

        var end = maxLength - 1;
        if (char.IsHighSurrogate(text[end - 1]))
        {
            end--;
        }

        return string.Concat(text.AsSpan(0, end), "…");
    }

    /// <summary>One evaluation: parses the body at most once and shares one regex time budget.</summary>
    private sealed class Context(CheckOutcome outcome, DateTimeOffset nowUtc)
    {
        private TimeSpan _regexBudget = TotalRegexBudget;
        private JsonNode? _json;
        private bool _parsed;

        public CheckOutcome Outcome { get; } = outcome;

        public DateTimeOffset NowUtc { get; } = nowUtc;

        public JsonNode? GetJson()
        {
            if (!_parsed)
            {
                _json = JsonNode.Parse(Outcome.ResponseBody);
                _parsed = true;
            }

            return _json;
        }

        public bool IsMatch(string input, string pattern)
        {
            if (_regexBudget <= TimeSpan.FromMilliseconds(1))
            {
                throw new RegexMatchTimeoutException(input, pattern, TotalRegexBudget);
            }

            var started = Stopwatch.GetTimestamp();
            try
            {
                var timeout = _regexBudget < RegexTimeout ? _regexBudget : RegexTimeout;
                // Not the static Regex.IsMatch: its cache would hold on to user patterns.
                return new Regex(pattern, RegexOptions.CultureInvariant, timeout).IsMatch(input);
            }
            finally
            {
                _regexBudget -= Stopwatch.GetElapsedTime(started);
            }
        }
    }
}
