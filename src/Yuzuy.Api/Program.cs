using Microsoft.EntityFrameworkCore;
using Yuzuy.Api.Auth;
using Yuzuy.Api.Endpoints;
using Yuzuy.Application;
using Yuzuy.Infrastructure;
using Yuzuy.Infrastructure.Persistence;
using Yuzuy.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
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
            .WithHeaders("Authorization", "Content-Type", "X-Dev-User-Id", "X-Dev-User-Email", "X-Dev-User-Name");
    });
});
builder.Services.AddYuzuyAuthentication(builder.Configuration, builder.Environment);
builder.Services.AddReviewerSignInRateLimit();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();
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
app.UseAuthorization();
app.UseRateLimiter();

app.MapDefaultEndpoints();
app.MapReviewerEndpoints();

var api = app.MapGroup("/api")
    .RequireAuthorization(AuthExtensions.ApiScopePolicy);

api.MapMeEndpoints();
api.MapTeamEndpoints();

api.MapGroup("/teams/{teamId:guid}")
    .AddEndpointFilter<TeamMembershipFilter>()
    .MapProjectEndpoints()
    .MapMonitorEndpoints()
    .MapIncidentEndpoints();

app.Run();

public partial class Program;
