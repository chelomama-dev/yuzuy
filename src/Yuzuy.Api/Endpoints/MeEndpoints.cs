using System.Security.Claims;
using System.Text.Json;
using Yuzuy.Api.Auth;
using Yuzuy.Application.Me;

namespace Yuzuy.Api.Endpoints;

public static class MeEndpoints
{
    public static RouteGroupBuilder MapMeEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/me", async (
            ClaimsPrincipal user,
            GetMeHandler handler,
            CancellationToken ct) =>
        {
            var response = await handler.HandleAsync(user.GetCallerIdentity(), ct);
            return Results.Ok(response);
        });

        api.MapPatch("/me", async (
            ClaimsPrincipal user,
            JsonElement body,
            UpdateMeHandler handler,
            CancellationToken ct) =>
        {
            string? timeZone = null;
            string? language = null;
            string? quietStart = null;
            string? quietEnd = null;
            var hasStart = false;
            var hasEnd = false;
            bool? emailAlertsEnabled = null;

            if (body.ValueKind == JsonValueKind.Object)
            {
                if (body.TryGetProperty("timeZone", out var tzEl) && tzEl.ValueKind == JsonValueKind.String)
                {
                    timeZone = tzEl.GetString();
                }

                if (body.TryGetProperty("language", out var languageEl))
                {
                    // Anything but a string (null included) is rejected: a language can't be unset.
                    language = languageEl.ValueKind == JsonValueKind.String ? languageEl.GetString() : string.Empty;
                }

                if (body.TryGetProperty("quietHoursStart", out var startEl))
                {
                    hasStart = true;
                    quietStart = startEl.ValueKind == JsonValueKind.String ? startEl.GetString() : null;
                }

                if (body.TryGetProperty("emailAlertsEnabled", out var emailEl)
                    && emailEl.ValueKind is JsonValueKind.True or JsonValueKind.False)
                {
                    emailAlertsEnabled = emailEl.GetBoolean();
                }

                if (body.TryGetProperty("quietHoursEnd", out var endEl))
                {
                    hasEnd = true;
                    quietEnd = endEl.ValueKind == JsonValueKind.String ? endEl.GetString() : null;
                }
            }

            var result = await handler.HandleAsync(
                user.GetCallerIdentity(),
                new UpdateMeRequest(timeZone, language, quietStart, quietEnd, hasStart, hasEnd, emailAlertsEnabled),
                ct);

            return result.IsSuccess
                ? Results.Ok(result.Value)
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        api.MapDelete("/me", async (
            ClaimsPrincipal user,
            DeleteMeHandler handler,
            CancellationToken ct) =>
        {
            await handler.HandleAsync(user.GetCallerIdentity(), ct);
            return Results.NoContent();
        });

        api.MapPut("/me/devices/{installationId:guid}", async (
            ClaimsPrincipal user,
            Guid installationId,
            RegisterDeviceRequest request,
            RegisterDeviceHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(user.GetCallerIdentity(), installationId, request, ct);
            return result.IsSuccess
                ? Results.NoContent()
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        api.MapDelete("/me/devices/{installationId:guid}", async (
            ClaimsPrincipal user,
            Guid installationId,
            UnregisterDeviceHandler handler,
            CancellationToken ct) =>
        {
            await handler.HandleAsync(user.GetCallerIdentity(), installationId, ct);
            return Results.NoContent();
        });

        return api;
    }
}
