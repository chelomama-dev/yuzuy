using Yuzuy.Api.Auth;
using Yuzuy.Application.Teams;

namespace Yuzuy.Api.Endpoints;

/// <summary>Lets only members of <c>{teamId}</c> through; everyone else gets 404 (ADR 0002).</summary>
public sealed class TeamMembershipFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var teamId = Guid.Parse((string)http.Request.RouteValues["teamId"]!);
        var access = http.RequestServices.GetRequiredService<TeamAccessService>();

        var result = await access.RequireMemberAsync(http.User.GetCallerIdentity(), teamId, http.RequestAborted);
        return result.IsSuccess ? await next(context) : ProblemDetailsMapper.ToHttpResult(result.Error!);
    }
}
