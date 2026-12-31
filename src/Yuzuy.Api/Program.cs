using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using Yuzuy.Api;
using Yuzuy.Api.Auth;
using Yuzuy.Api.Endpoints;
using Yuzuy.Application;
using Yuzuy.Infrastructure;
using Yuzuy.Infrastructure.Persistence;
using Yuzuy.Domain.Users;
using Yuzuy.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddSingleton<IExternalScopeProvider, PingTokenScopeProvider>();
builder.Services.AddProblemDetails();
// Malformed input is a 400 in every environment; by default Development throws, which surfaces as a 500.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
builder.Services.AddOpenApi();
var configuredCorsOrigins = builder.Configuration["Cors:AllowedOrigins"]
    ?.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
    ?? [];
var allowedCorsOrigins = configuredCorsOrigins.Length > 0
    ? configuredCorsOrigins
    : builder.Environment.IsDevelopment()
        ? ["http://localhost:5173", "http://127.0.0.1:5173"]
        : ["https://app.getyuzuy.com"];

builder.Services.AddCors(options =>
{
    options.AddPolicy("YuzuyWeb", policy =>
    {
        policy.WithOrigins(allowedCorsOrigins)
            .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE", "OPTIONS")
            .WithHeaders("Authorization", "Content-Type", "Accept-Language", "X-Dev-User-Id", "X-Dev-User-Email", "X-Dev-User-Name");
    });
});
// User-facing error details follow Accept-Language; anything else gets English.
builder.Services.AddRequestLocalization(options =>
{
    string[] cultures = [.. UserLanguages.All];
    options.SetDefaultCulture(UserLanguages.Default)
        .AddSupportedCultures(cultures)
        .AddSupportedUICultures(cultures);
    options.FallBackToParentUICultures = true;
    options.FallBackToParentCultures = true;
    // Only the header: no culture from query strings or cookies.
    options.RequestCultureProviders = [new AcceptLanguageHeaderRequestCultureProvider()];
});
builder.AddRequestLimits();
builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);
builder.Services.AddYuzuyAuthentication(builder.Configuration, builder.Environment);
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddSingleton<DatabaseHealth>();
builder.Services.AddSingleton<WorkerHealth>();

var app = builder.Build();

app.UseSecurityHeaders();
app.UseExceptionHandler();
app.UseRequestLocalization();
// Gives ProblemDetails bodies to errors the framework returns empty (binding failures, 401, unknown routes).
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

if (!string.IsNullOrWhiteSpace(app.Configuration.GetConnectionString("yuzuydb")))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<YuzuyDbContext>();
    await db.Database.MigrateAsync();
}

app.UseCors("YuzuyWeb");
app.UseAuthentication();
// After authentication, because the limit is per user; after CORS, so the web app can read the 429.
app.UseRateLimiter();
app.UseAuthorization();

app.MapDefaultEndpoints();
app.MapPublicHealthChecks();
app.MapEmailEndpoints();
app.MapPingEndpoints();

var api = app.MapGroup("/api")
    .RequireAuthorization(AuthExtensions.ApiScopePolicy);

api.MapMeEndpoints();
api.MapTeamEndpoints();

api.MapGroup("/teams/{teamId:guid}")
    .AddEndpointFilter<TeamMembershipFilter>()
    .MapAccessTokenEndpoints()
    .MapAlertChannelEndpoints();

app.MapCurrentAccessTokenEndpoint();

// Outside the group above, whose policy would also apply and keep access tokens out.
app.MapGroup("/api/teams/{teamId:guid}")
    .RequireAuthorization(AuthExtensions.TeamResourcePolicy)
    .AddEndpointFilter<TeamMembershipFilter>()
    .MapProjectEndpoints()
    .MapMonitorEndpoints()
    .MapHeartbeatEndpoints()
    .MapIncidentEndpoints();

app.Run();

public partial class Program;
