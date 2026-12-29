using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Yuzuy.Cli;

/// <summary>Talks JSON to the API. Responses stay as JSON, so <c>--json</c> prints exactly what the API sent.</summary>
internal sealed class ApiClient : IDisposable
{
    private readonly HttpClient _http;
    private JsonObject? _currentToken;

    public ApiClient(HttpMessageHandler handler, Uri apiUrl, string token)
    {
        if (token.Any(c => c is <= ' ' or > '~'))
        {
            throw new CliException(ExitCodes.Auth, "That is not an access token.");
        }

        _http = new HttpClient(handler, disposeHandler: false) { BaseAddress = apiUrl, Timeout = TimeSpan.FromSeconds(60) };
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("yuzuy-cli", CliApp.Version));
        _http.DefaultRequestHeaders.Add("Accept-Language", "en");
    }

    /// <summary>The token's own details, including the only team it works on.</summary>
    public async Task<JsonObject> GetCurrentTokenAsync(CancellationToken ct) =>
        _currentToken ??= await SendAsync(HttpMethod.Get, "/api/token", null, ct);

    public async Task<JsonObject> TeamAsync(HttpMethod method, string path, JsonObject? body, CancellationToken ct)
    {
        var teamId = (await GetCurrentTokenAsync(ct)).Text("teamId");
        return await SendAsync(method, $"/api/teams/{teamId}/{path}", body, ct);
    }

    public Task<JsonObject> GetAsync(string path, CancellationToken ct) => TeamAsync(HttpMethod.Get, path, null, ct);

    /// <summary>An empty object when the response has no body.</summary>
    private async Task<JsonObject> SendAsync(HttpMethod method, string path, JsonObject? body, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        }

        HttpResponseMessage response;
        string text;
        try
        {
            response = await _http.SendAsync(request, ct);
            text = await response.Content.ReadAsStringAsync(ct);
        }
        catch (HttpRequestException e)
        {
            throw new CliException(ExitCodes.Error, $"Could not reach {_http.BaseAddress!.Host}: {e.Message}");
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new CliException(ExitCodes.Error, $"{_http.BaseAddress!.Host} took too long to answer.");
        }

        using (response)
        {
            var json = Parse(text);
            if (!response.IsSuccessStatusCode)
            {
                throw Failure(response, json);
            }

            return json ?? (text.Length == 0
                ? []
                : throw new CliException(ExitCodes.Error, $"{_http.BaseAddress!.Host} did not answer with JSON."));
        }
    }

    private static JsonObject? Parse(string text)
    {
        try
        {
            return text.Length == 0 ? null : JsonNode.Parse(text) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static CliException Failure(HttpResponseMessage response, JsonObject? problem)
    {
        var status = (int)response.StatusCode;
        var detail = problem?["detail"]?.ToString();
        if (problem?["errors"] is JsonObject errors)
        {
            detail = string.Join("\n", errors.SelectMany(field => field.Value is JsonArray messages
                ? messages.Select(message => $"{field.Key}: {message}")
                : []));
        }

        return response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => new CliException(
                ExitCodes.Auth, "The access token is not valid: it was revoked or has expired. Run 'yuzuy login'.", status),
            HttpStatusCode.Forbidden => new CliException(
                ExitCodes.Auth, detail ?? "This access token can't do that.", status),
            HttpStatusCode.NotFound => new CliException(ExitCodes.NotFound, detail ?? "Not found.", status),
            _ => new CliException(
                ExitCodes.Error, string.IsNullOrEmpty(detail) ? $"The API answered with HTTP {status}." : detail, status)
        };
    }

    public void Dispose() => _http.Dispose();
}
