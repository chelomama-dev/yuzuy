using Yuzuy.Api.Auth;
using Yuzuy.Api.Endpoints;
using Yuzuy.Application;
using Yuzuy.Infrastructure;
using Yuzuy.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddYuzuyAuthentication(builder.Configuration, builder.Environment);
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapDefaultEndpoints();

var api = app.MapGroup("/api")
    .RequireAuthorization(AuthExtensions.ApiScopePolicy);

api.MapMeEndpoints();
api.MapTeamEndpoints();

app.Run();

public partial class Program;
