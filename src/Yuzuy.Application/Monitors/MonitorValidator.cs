using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Yuzuy.Application.Checks;
using Yuzuy.Application.Common;
using Yuzuy.Domain.Monitors;

namespace Yuzuy.Application.Monitors;

/// <summary>Normalizes the fields of a monitor, collecting errors by field name.</summary>
internal sealed class MonitorValidator
{
    private const int MaxAssertions = 50;
    private const int MaxHeaderValueLength = 8192;
    private const int MaxTotalHeadersLength = 16 * 1024;
    private const int MaxBodyBytes = 64 * 1024;

    private static readonly string[] HttpMethods = ["GET", "POST", "PUT", "PATCH", "DELETE", "HEAD"];

    // Framing and connection headers belong to the HTTP stack; letting users set them invites request smuggling.
    private static readonly HashSet<string> ReservedHeaders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Connection", "Content-Length", "Expect", "Keep-Alive", "Proxy-Authorization", "Proxy-Connection",
        "TE", "Trailer", "Transfer-Encoding", "Upgrade"
    };

    private static readonly SearchValues<char> HeaderNameChars = SearchValues.Create(
        "!#$%&'*+-.^_`|~0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz");

    private readonly Dictionary<string, string[]> _errors = [];

    public bool HasErrors => _errors.Count > 0;

    public AppError ToError() => AppError.Validation(_errors);

    public void Fail(string field, string message) => _errors.TryAdd(field, [message]);

    public string Name(string? value)
    {
        var name = value?.Trim() ?? string.Empty;
        if (name.Length is < 1 or > 120)
        {
            Fail("name", "Monitor name must be between 1 and 120 characters.");
        }

        return name;
    }

    public string Url(string? value)
    {
        var url = value?.Trim() ?? string.Empty;
        if (url.Length > 2048
            || !Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || uri.Host.Length == 0)
        {
            Fail("url", "URL must be an absolute http:// or https:// URL of at most 2048 characters.");
        }
        else if (uri.UserInfo.Length > 0)
        {
            // URLs are returned in plaintext, so credentials must not live in them.
            Fail("url", "URL must not contain credentials; use an Authorization header instead.");
        }

        return url;
    }

    public string HttpMethod(string? value)
    {
        var method = value?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!HttpMethods.Contains(method))
        {
            Fail("httpMethod", $"HTTP method must be one of: {string.Join(", ", HttpMethods)}.");
        }

        return method;
    }

    public int IntervalSeconds(int? value)
    {
        if (value is null or < FreePlanLimits.MinIntervalSeconds or > FreePlanLimits.MaxIntervalSeconds)
        {
            Fail(
                "intervalSeconds",
                $"Interval must be between {FreePlanLimits.MinIntervalSeconds} and {FreePlanLimits.MaxIntervalSeconds} seconds.");
        }

        return value ?? 0;
    }

    public int PeriodSeconds(int? value)
    {
        if (value is null or < FreePlanLimits.MinIntervalSeconds or > FreePlanLimits.MaxPingPeriodSeconds)
        {
            Fail(
                "periodSeconds",
                $"Period must be between {FreePlanLimits.MinIntervalSeconds} and {FreePlanLimits.MaxPingPeriodSeconds} seconds.");
        }

        return value ?? 0;
    }

    public int GraceSeconds(int? value)
    {
        if (value is null or < FreePlanLimits.MinPingGraceSeconds or > FreePlanLimits.MaxPingGraceSeconds)
        {
            Fail(
                "graceSeconds",
                $"Grace must be between {FreePlanLimits.MinPingGraceSeconds} and {FreePlanLimits.MaxPingGraceSeconds} seconds.");
        }

        return value ?? 0;
    }

    public int TimeoutMs(int? value)
    {
        if (value is null or < 1000 or > 30000)
        {
            Fail("timeoutMs", "Timeout must be between 1000 and 30000 milliseconds.");
        }

        return value ?? 0;
    }

    public string? Body(string? value)
    {
        if (value is not null && Encoding.UTF8.GetByteCount(value) > MaxBodyBytes)
        {
            Fail("body", $"Body must be at most {MaxBodyBytes} bytes in UTF-8.");
        }

        return value;
    }

    /// <summary>Error messages name no header value: they are secrets.</summary>
    public IReadOnlyDictionary<string, string> Headers(Dictionary<string, string?>? value)
    {
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (value is null)
        {
            return headers;
        }

        if (value.Count > 20)
        {
            Fail("headers", "At most 20 headers are allowed.");
            return headers;
        }

        foreach (var (rawName, headerValue) in value)
        {
            var name = rawName.Trim();
            if (name.Length is < 1 or > 128 || name.AsSpan().ContainsAnyExcept(HeaderNameChars))
            {
                Fail("headers", "Header names must be valid HTTP tokens of at most 128 characters.");
            }
            else if (ReservedHeaders.Contains(name))
            {
                Fail("headers", $"The header '{name}' cannot be customized.");
            }
            else if (headerValue is null || headerValue.Length > MaxHeaderValueLength
                     || headerValue.Any(c => c is < ' ' and not '\t' or > '~'))
            {
                Fail("headers", $"The value of '{name}' must be printable ASCII text of at most {MaxHeaderValueLength} characters.");
            }
            else if (!headers.TryAdd(name, headerValue))
            {
                Fail("headers", $"The header '{name}' is repeated.");
            }
        }

        // Names and values are ASCII by now, so characters are bytes.
        if (headers.Sum(h => h.Key.Length + h.Value.Length) > MaxTotalHeadersLength)
        {
            Fail("headers", $"Headers must be at most {MaxTotalHeadersLength} characters in total, names plus values.");
        }

        return headers;
    }

    public List<MonitorAssertion> Assertions(List<AssertionRequest>? value)
    {
        var assertions = new List<MonitorAssertion>();
        if (value is null)
        {
            return assertions;
        }

        if (value.Count > MaxAssertions)
        {
            Fail("assertions", $"At most {MaxAssertions} assertions are allowed.");
            return assertions;
        }

        for (var i = 0; i < value.Count; i++)
        {
            if (Assertion(value[i], i) is { } assertion)
            {
                assertions.Add(assertion);
            }
        }

        return assertions;
    }

    private MonitorAssertion? Assertion(AssertionRequest? request, int index)
    {
        var field = $"assertions[{index}]";
        if (request is null)
        {
            Fail(field, "Assertion must be an object.");
            return null;
        }

        var hasType = MonitorEnums.TryParse<AssertionType>(request.Type, out var type);
        var hasOperator = MonitorEnums.TryParse<AssertionOperator>(request.Operator, out var op);
        if (!hasType)
        {
            Fail($"{field}.type", "Unknown assertion type.");
        }

        if (!hasOperator)
        {
            Fail($"{field}.operator", "Unknown assertion operator.");
        }
        else if (hasType && !IsAllowed(type, op))
        {
            Fail($"{field}.operator", $"The operator '{request.Operator}' does not apply to '{request.Type}'.");
        }

        if (!MonitorEnums.TryParse<AssertionSeverity>(request.Severity, out var severity))
        {
            Fail($"{field}.severity", "Severity must be 'degraded' or 'down'.");
        }

        if (!hasType || !hasOperator)
        {
            return null;
        }

        var target = Target(request.Target, type, $"{field}.target");
        ValidateExpectedValue(request.ExpectedValue, type, op, $"{field}.expectedValue");

        return new MonitorAssertion
        {
            Position = index,
            Type = type,
            Target = target,
            Operator = op,
            ExpectedValue = op == AssertionOperator.Exists ? null : request.ExpectedValue,
            Severity = severity
        };
    }

    private static bool IsAllowed(AssertionType type, AssertionOperator op) => type switch
    {
        AssertionType.JsonPath or AssertionType.Header => true,
        AssertionType.Regex => op is AssertionOperator.Matches or AssertionOperator.NotEquals,
        AssertionType.StatusCode when op == AssertionOperator.Matches => true,
        _ => op is AssertionOperator.Equals or AssertionOperator.NotEquals
            or AssertionOperator.LessThanOrEqual or AssertionOperator.GreaterThanOrEqual
    };

    private string? Target(string? value, AssertionType type, string field)
    {
        var target = value?.Trim();
        switch (type)
        {
            case AssertionType.JsonPath:
                if (!JsonPathGuard.IsSupported(target))
                {
                    Fail(field, "Target must be a valid JSONPath without unions, root references in filters, "
                        + "match()/search(), more than one '..' segment, or more than four '@'.");
                }

                return target;
            case AssertionType.Header:
                if (string.IsNullOrEmpty(target) || target.Length > 128 || target.AsSpan().ContainsAnyExcept(HeaderNameChars))
                {
                    Fail(field, "Target must be a valid header name.");
                }

                return target;
            default:
                return null;
        }
    }

    private void ValidateExpectedValue(string? value, AssertionType type, AssertionOperator op, string field)
    {
        if (op == AssertionOperator.Exists)
        {
            return;
        }

        if (string.IsNullOrEmpty(value) && !(value is not null && op is AssertionOperator.Equals or AssertionOperator.NotEquals))
        {
            Fail(field, "Expected value is required.");
        }
        else if (value!.Length > 2048)
        {
            Fail(field, "Expected value must be at most 2048 characters.");
        }
        else if (type == AssertionType.Regex || op == AssertionOperator.Matches)
        {
            if (!IsValidRegex(value))
            {
                Fail(field, "Expected value must be a valid regular expression.");
            }
        }
        else if (type is AssertionType.StatusCode or AssertionType.MaxLatencyMs or AssertionType.MinSslDays)
        {
            if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out _))
            {
                Fail(field, "Expected value must be a whole number.");
            }
        }
        else if (op is AssertionOperator.LessThanOrEqual or AssertionOperator.GreaterThanOrEqual
                 && !decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
        {
            Fail(field, "Expected value must be a number.");
        }
    }

    private static bool IsValidRegex(string pattern)
    {
        try
        {
            _ = new Regex(pattern, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(250));
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
