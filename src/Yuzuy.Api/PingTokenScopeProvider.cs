using System.Diagnostics;
using Yuzuy.ServiceDefaults;

namespace Yuzuy.Api;

/// <summary>
/// Keeps heartbeat tokens out of the logs. ASP.NET Core attaches the request path to every log of a request, and takes
/// it before any middleware runs, so it can only be replaced here.
/// </summary>
internal sealed class PingTokenScopeProvider : IExternalScopeProvider
{
    private static readonly KeyValuePair<string, object?>[] Redacted =
        [new("RequestPath", $"{Extensions.PingPath}/redacted")];

    private readonly LoggerExternalScopeProvider _inner = new();

    public void ForEachScope<TState>(Action<object?, TState> callback, TState state)
    {
        // The default provider, which this one replaces, adds the trace ids.
        if (Activity.Current is { } activity)
        {
            callback(
                new KeyValuePair<string, object?>[]
                {
                    new("SpanId", activity.SpanId.ToHexString()),
                    new("TraceId", activity.TraceId.ToHexString()),
                    new("ParentId", activity.ParentSpanId.ToHexString())
                },
                state);
        }

        _inner.ForEachScope(callback, state);
    }

    public IDisposable Push(object? state) => _inner.Push(IsPing(state) ? Redacted : state);

    private static bool IsPing(object? state) =>
        state is IReadOnlyList<KeyValuePair<string, object?>> properties
        && properties.Any(p => p.Key == "RequestPath"
            && p.Value?.ToString()?.StartsWith($"{Extensions.PingPath}/", StringComparison.OrdinalIgnoreCase) == true);
}
