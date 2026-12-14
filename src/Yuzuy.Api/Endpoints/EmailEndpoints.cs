using Yuzuy.Application.Me;
using Yuzuy.Application.Common;

namespace Yuzuy.Api.Endpoints;

public static class EmailEndpoints
{
    /// <summary>
    /// <c>POST /api/email/unsubscribe?token=</c>: the one-click unsubscribe from alert emails (RFC 8058, ADR 0009).
    /// No sign-in; the token can only turn email alerts off. Any body (<c>List-Unsubscribe=One-Click</c>) is ignored.
    /// </summary>
    public static IEndpointRouteBuilder MapEmailEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/email/unsubscribe", async (
                string? token,
                UnsubscribeEmailAlertsHandler handler,
                CancellationToken ct) =>
            await handler.HandleAsync(token, ct)
                ? Results.NoContent()
                : Results.Problem(
                    statusCode: StatusCodes.Status400BadRequest,
                    title: "Invalid unsubscribe link",
                    detail: UserMessages.InvalidUnsubscribeLink))
            .AllowAnonymous()
            .DisableAntiforgery();

        return app;
    }
}
