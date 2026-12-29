using Yuzuy.Api.Auth;
using Yuzuy.Application.Common;
using Yuzuy.Application.Teams;

namespace Yuzuy.Api.Endpoints;

/// <summary>
/// Lets only members of <c>{teamId}</c> through; everyone else gets 404. An access token also has to be for this team,
/// and only a write token can do anything but read.
/// </summary>
public sealed class TeamMembershipFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var teamId = Guid.Parse((string)http.Request.RouteValues["teamId"]!);
        if (http.User.IsAccessToken())
        {
            // No membership query: the token was just read, and its foreign key means its owner is a member.
            if (http.User.GetAccessTokenTeamId() != teamId)
            {
                return ProblemDetailsMapper.ToHttpResult(AppError.NotFound($"Team {teamId} was not found."));
            }

            return HttpMethods.IsGet(http.Request.Method) || http.User.CanWrite()
                ? await next(context)
                : ProblemDetailsMapper.ToHttpResult(AppError.Forbidden(UserMessages.ReadOnlyAccessToken));
        }

        var access = http.RequestServices.GetRequiredService<TeamAccessService>();

        var result = await access.RequireMemberAsync(http.User.GetCallerIdentity(), teamId, http.RequestAborted);
        return result.IsSuccess ? await next(context) : ProblemDetailsMapper.ToHttpResult(result.Error!);
    }
}
