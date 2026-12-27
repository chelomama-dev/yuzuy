using System.Diagnostics;
using Yuzuy.Application.Checks;
using Yuzuy.Domain.Monitors;

namespace Yuzuy.UnitTests;

public sealed class AssertionEvaluatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    private static readonly CheckOutcome Ok = new()
    {
        HttpStatusCode = 200,
        TotalMs = 142,
        SslExpiresAtUtc = Now.AddDays(45),
        ResponseHeaders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Content-Type"] = "application/json; charset=utf-8"
        },
        ResponseBody = """
            {"status":"ok","count":3,"price":1.50,"up":true,"none":null,
             "items":[{"id":1,"name":"a"},{"id":2,"name":"b"}]}
            """
    };

    private static CheckEvaluation Evaluate(
        CheckOutcome outcome,
        AssertionType type,
        string? target,
        AssertionOperator op,
        string? expected,
        AssertionSeverity severity = AssertionSeverity.Down) =>
        AssertionEvaluator.Evaluate(
            outcome,
            [new MonitorAssertion { Type = type, Target = target, Operator = op, ExpectedValue = expected, Severity = severity }],
            Now);

    [Theory]
    // statusCode
    [InlineData(AssertionType.StatusCode, null, AssertionOperator.Equals, "200")]
    [InlineData(AssertionType.StatusCode, null, AssertionOperator.NotEquals, "500")]
    [InlineData(AssertionType.StatusCode, null, AssertionOperator.LessThanOrEqual, "299")]
    [InlineData(AssertionType.StatusCode, null, AssertionOperator.GreaterThanOrEqual, "200")]
    [InlineData(AssertionType.StatusCode, null, AssertionOperator.Matches, "^2..$")]
    // jsonPath
    [InlineData(AssertionType.JsonPath, "$.status", AssertionOperator.Equals, "ok")]
    [InlineData(AssertionType.JsonPath, "$.status", AssertionOperator.NotEquals, "error")]
    [InlineData(AssertionType.JsonPath, "$.status", AssertionOperator.Contains, "o")]
    [InlineData(AssertionType.JsonPath, "$.status", AssertionOperator.Matches, "^ok$")]
    [InlineData(AssertionType.JsonPath, "$.status", AssertionOperator.Exists, null)]
    [InlineData(AssertionType.JsonPath, "$.count", AssertionOperator.Equals, "3")]
    [InlineData(AssertionType.JsonPath, "$.price", AssertionOperator.Equals, "1.5")]
    [InlineData(AssertionType.JsonPath, "$.count", AssertionOperator.LessThanOrEqual, "3")]
    [InlineData(AssertionType.JsonPath, "$.count", AssertionOperator.GreaterThanOrEqual, "2.5")]
    [InlineData(AssertionType.JsonPath, "$.up", AssertionOperator.Equals, "true")]
    [InlineData(AssertionType.JsonPath, "$.none", AssertionOperator.Equals, "null")]
    [InlineData(AssertionType.JsonPath, "$.none", AssertionOperator.Exists, null)]
    [InlineData(AssertionType.JsonPath, "$.items[*].name", AssertionOperator.Equals, "b")]
    [InlineData(AssertionType.JsonPath, "$.items[*].name", AssertionOperator.NotEquals, "z")]
    [InlineData(AssertionType.JsonPath, "$.items[?@.id==2].name", AssertionOperator.Equals, "b")]
    [InlineData(AssertionType.JsonPath, "$.items[0]", AssertionOperator.Contains, "\"name\":\"a\"")]
    // regex
    [InlineData(AssertionType.Regex, null, AssertionOperator.Matches, "\"status\"\\s*:\\s*\"ok\"")]
    [InlineData(AssertionType.Regex, null, AssertionOperator.NotEquals, "fatal|exception")]
    // header
    [InlineData(AssertionType.Header, "content-type", AssertionOperator.Contains, "json")]
    [InlineData(AssertionType.Header, "Content-Type", AssertionOperator.Exists, null)]
    [InlineData(AssertionType.Header, "Content-Type", AssertionOperator.Matches, "^application/")]
    // maxLatencyMs
    [InlineData(AssertionType.MaxLatencyMs, null, AssertionOperator.LessThanOrEqual, "142")]
    // minSslDays
    [InlineData(AssertionType.MinSslDays, null, AssertionOperator.GreaterThanOrEqual, "45")]
    public void Evaluate_SatisfiedAssertion_IsUp(AssertionType type, string? target, AssertionOperator op, string? expected)
    {
        var result = Evaluate(Ok, type, target, op, expected);

        Assert.Equal(new CheckEvaluation(MonitorStatus.Up, null), result);
    }

    [Theory]
    [InlineData(AssertionType.StatusCode, null, AssertionOperator.Equals, "201")]
    [InlineData(AssertionType.StatusCode, null, AssertionOperator.NotEquals, "200")]
    [InlineData(AssertionType.StatusCode, null, AssertionOperator.LessThanOrEqual, "199")]
    [InlineData(AssertionType.StatusCode, null, AssertionOperator.GreaterThanOrEqual, "201")]
    [InlineData(AssertionType.StatusCode, null, AssertionOperator.Matches, "^5")]
    [InlineData(AssertionType.JsonPath, "$.status", AssertionOperator.Equals, "OK")]
    [InlineData(AssertionType.JsonPath, "$.status", AssertionOperator.NotEquals, "ok")]
    [InlineData(AssertionType.JsonPath, "$.items[*].name", AssertionOperator.NotEquals, "a")]
    [InlineData(AssertionType.JsonPath, "$.missing", AssertionOperator.Exists, null)]
    [InlineData(AssertionType.JsonPath, "$.missing", AssertionOperator.NotEquals, "x")]
    [InlineData(AssertionType.JsonPath, "$.status", AssertionOperator.LessThanOrEqual, "3")]
    [InlineData(AssertionType.JsonPath, "not a path", AssertionOperator.Exists, null)]
    [InlineData(AssertionType.Regex, null, AssertionOperator.Matches, "fatal")]
    [InlineData(AssertionType.Regex, null, AssertionOperator.NotEquals, "status")]
    [InlineData(AssertionType.Regex, null, AssertionOperator.Matches, "(unclosed")]
    [InlineData(AssertionType.Header, "X-Missing", AssertionOperator.Exists, null)]
    [InlineData(AssertionType.Header, "X-Missing", AssertionOperator.NotEquals, "x")]
    [InlineData(AssertionType.Header, "Content-Type", AssertionOperator.Equals, "text/html")]
    [InlineData(AssertionType.MaxLatencyMs, null, AssertionOperator.LessThanOrEqual, "141")]
    [InlineData(AssertionType.MinSslDays, null, AssertionOperator.GreaterThanOrEqual, "46")]
    public void Evaluate_ViolatedAssertion_IsDownWithSummary(AssertionType type, string? target, AssertionOperator op, string? expected)
    {
        var result = Evaluate(Ok, type, target, op, expected);

        Assert.Equal(MonitorStatus.Down, result.Status);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorSummary));
    }

    [Fact]
    public void Evaluate_OnlyDegradedSeverityFails_IsDegraded()
    {
        var result = Evaluate(Ok, AssertionType.MaxLatencyMs, null, AssertionOperator.LessThanOrEqual, "100", AssertionSeverity.Degraded);

        Assert.Equal(MonitorStatus.Degraded, result.Status);
        Assert.NotNull(result.ErrorSummary);
    }

    [Fact]
    public void Evaluate_DegradedAndDownBothFail_IsDownAndReportsBoth()
    {
        var result = AssertionEvaluator.Evaluate(
            Ok,
            [
                new MonitorAssertion { Type = AssertionType.MaxLatencyMs, Operator = AssertionOperator.LessThanOrEqual, ExpectedValue = "1", Severity = AssertionSeverity.Degraded },
                new MonitorAssertion { Type = AssertionType.StatusCode, Operator = AssertionOperator.Equals, ExpectedValue = "204", Severity = AssertionSeverity.Down }
            ],
            Now);

        Assert.Equal(MonitorStatus.Down, result.Status);
        Assert.Contains("maxLatencyMs", result.ErrorSummary);
        Assert.Contains("statusCode", result.ErrorSummary);
    }

    [Fact]
    public void Evaluate_TransportError_IsDownEvenWhenAssertionsAreOnlyDegraded()
    {
        var result = Evaluate(
            new CheckOutcome { Error = "The check timed out after 1000 ms." },
            AssertionType.StatusCode, null, AssertionOperator.Equals, "200", AssertionSeverity.Degraded);

        Assert.Equal(new CheckEvaluation(MonitorStatus.Down, "The check timed out after 1000 ms."), result);
    }

    [Theory]
    [InlineData(200, MonitorStatus.Up)]
    [InlineData(304, MonitorStatus.Up)]
    [InlineData(404, MonitorStatus.Down)]
    [InlineData(503, MonitorStatus.Down)]
    public void Evaluate_WithoutStatusCodeAssertion_TreatsHttpErrorsAsDown(int status, MonitorStatus expected)
    {
        var result = AssertionEvaluator.Evaluate(Ok with { HttpStatusCode = status }, [], Now);

        Assert.Equal(expected, result.Status);
    }

    [Fact]
    public void Evaluate_ExplicitStatusCodeAssertion_ReplacesTheImplicitHttpErrorRule()
    {
        var result = Evaluate(Ok with { HttpStatusCode = 401 }, AssertionType.StatusCode, null, AssertionOperator.Equals, "401");

        Assert.Equal(MonitorStatus.Up, result.Status);
    }

    [Fact]
    public void Evaluate_MinSslDaysWithoutCertificate_Fails()
    {
        var result = Evaluate(Ok with { SslExpiresAtUtc = null }, AssertionType.MinSslDays, null, AssertionOperator.GreaterThanOrEqual, "0");

        Assert.Equal(MonitorStatus.Down, result.Status);
    }

    [Theory]
    [InlineData("")]
    [InlineData("<html>not json</html>")]
    public void Evaluate_JsonPathOnNonJsonBody_Fails(string body)
    {
        var result = Evaluate(Ok with { ResponseBody = body }, AssertionType.JsonPath, "$.status", AssertionOperator.Exists, null);

        Assert.Equal(MonitorStatus.Down, result.Status);
    }

    [Theory]
    [InlineData(AssertionType.Regex, null)]
    [InlineData(AssertionType.JsonPath, "$.v")]
    public void Evaluate_CatastrophicRegex_FailsFastInsteadOfHanging(AssertionType type, string? target)
    {
        var evil = new string('a', 40) + "!";
        var outcome = Ok with { ResponseBody = $$"""{"v":"{{evil}}"}""" };
        var stopwatch = Stopwatch.StartNew();

        var result = Evaluate(outcome, type, target, AssertionOperator.Matches, "(a+)+$");

        Assert.Equal(MonitorStatus.Down, result.Status);
        Assert.Contains("timed out", result.ErrorSummary);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(5), $"Took {stopwatch.Elapsed}.");
    }

    [Theory]
    [InlineData(JsonPathGuard.MaxDocumentValues - 1, MonitorStatus.Up)]
    [InlineData(JsonPathGuard.MaxDocumentValues, MonitorStatus.Down)]
    public void Evaluate_JsonPath_LimitsTheValuesOfTheDocument(int items, MonitorStatus expected)
    {
        // The array is a value too.
        var outcome = Ok with { ResponseBody = $"[{string.Join(',', Enumerable.Repeat("0", items))}]" };

        var result = Evaluate(outcome, AssertionType.JsonPath, "$[0]", AssertionOperator.Equals, "0");

        Assert.Equal(expected, result.Status);
        Assert.Equal(expected == MonitorStatus.Down, result.ErrorSummary?.Contains("JSON values") ?? false);
    }

    [Fact]
    public void Evaluate_ManyExpensiveJsonPaths_ShareOneTimeBudget()
    {
        const int depth = 60;
        var values = string.Join(',', Enumerable.Repeat("0", JsonPathGuard.MaxDocumentValues - depth));
        var outcome = Ok with { ResponseBody = new string('[', depth) + values + new string(']', depth) };
        var assertions = Enumerable.Range(0, 50).Select(_ => new MonitorAssertion
        {
            Type = AssertionType.JsonPath,
            Target = "$..[?@==@&&@==@]",
            Operator = AssertionOperator.Equals,
            ExpectedValue = "never",
            Severity = AssertionSeverity.Down
        }).ToList();
        Assert.True(JsonPathGuard.IsSupported(assertions[0].Target));
        var stopwatch = Stopwatch.StartNew();

        var result = AssertionEvaluator.Evaluate(outcome, assertions, Now);

        Assert.Equal(MonitorStatus.Down, result.Status);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(8), $"Took {stopwatch.Elapsed}.");
    }

    [Fact]
    public void Evaluate_JsonPathOnAnInvalidSurrogate_FailsInsteadOfThrowing()
    {
        var outcome = Ok with { ResponseBody = """{"v":"\ud800"}""" };

        var result = Evaluate(outcome, AssertionType.JsonPath, "$.v", AssertionOperator.Equals, "x");

        Assert.Equal(MonitorStatus.Down, result.Status);
        Assert.Contains("could not be evaluated", result.ErrorSummary);
    }

    [Fact]
    public void Evaluate_ManyCatastrophicRegexes_ShareOneTimeBudget()
    {
        var outcome = Ok with { ResponseBody = new string('a', 40) + "!" };
        var assertions = Enumerable.Range(0, 50).Select(_ => new MonitorAssertion
        {
            Type = AssertionType.Regex,
            Operator = AssertionOperator.Matches,
            ExpectedValue = "(a+)+$",
            Severity = AssertionSeverity.Down
        });
        var stopwatch = Stopwatch.StartNew();

        var result = AssertionEvaluator.Evaluate(outcome, assertions, Now);

        Assert.Equal(MonitorStatus.Down, result.Status);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(5), $"Took {stopwatch.Elapsed}.");
    }

    [Fact]
    public void Evaluate_FailedContentAssertions_NeverEchoResponseContent()
    {
        // An echo endpoint can reflect the monitor's own write-only headers.
        var outcome = Ok with
        {
            ResponseBody = """{"auth":"Bearer top-secret"}""",
            ResponseHeaders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["X-Echo"] = "Bearer top-secret" }
        };

        foreach (var (type, target) in new[] { (AssertionType.JsonPath, "$.auth"), (AssertionType.Regex, null), (AssertionType.Header, "X-Echo") })
        {
            var result = Evaluate(outcome, type, target, AssertionOperator.Matches, "^never$");

            Assert.Equal(MonitorStatus.Down, result.Status);
            Assert.DoesNotContain("top-secret", result.ErrorSummary);
        }
    }

    [Fact]
    public void Evaluate_LongSummary_IsTruncated()
    {
        var assertions = Enumerable.Range(0, 50).Select(_ => new MonitorAssertion
        {
            Type = AssertionType.Header,
            Target = new string('h', 100),
            Operator = AssertionOperator.Exists,
            Severity = AssertionSeverity.Down
        });

        var result = AssertionEvaluator.Evaluate(Ok, assertions, Now);

        Assert.True(result.ErrorSummary!.Length <= AssertionEvaluator.MaxSummaryLength);
    }

    [Theory]
    [InlineData("$.status")]
    [InlineData("$")]
    [InlineData("$..name")]
    [InlineData("$.items[0].name")]
    [InlineData("$.items[-1:]")]
    [InlineData("$.items[?@.id==2].name")]
    [InlineData("$['weird name']")]
    public void IsSupportedJsonPath_OrdinaryExpression_ReturnsTrue(string path) =>
        Assert.True(JsonPathGuard.IsSupported(path));

    [Theory]
    [InlineData("")]
    [InlineData("status")]
    [InlineData("$.items[")]
    [InlineData("$[?search(@.a,'(a+)+$')]")]
    [InlineData("$[?match(@.a, '(a+)+$')]")]
    [InlineData("$[?search (@.a, 'a')]")]
    [InlineData("$[?count($..*)>1]")]
    [InlineData("$[?@.a==$.b]")]
    [InlineData("$..a..b..c")]
    [InlineData("$..*..*")]
    [InlineData("$..[?@==@&&@==@&&@==@]")]
    [InlineData("$[*,*][*,*][*,*]")]
    public void IsSupportedJsonPath_InvalidOrUnboundedCost_ReturnsFalse(string path) =>
        Assert.False(JsonPathGuard.IsSupported(path));
}
