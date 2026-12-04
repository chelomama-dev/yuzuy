using Yuzuy.Application.Common;

namespace Yuzuy.Api.Endpoints;

public static class ProblemDetailsMapper
{
    public static IResult ToHttpResult(AppError error) => error.Kind switch
    {
        AppErrorKind.Validation => Results.ValidationProblem(
            error.ValidationErrors is not null
                ? new Dictionary<string, string[]>(error.ValidationErrors)
                : new Dictionary<string, string[]> { ["error"] = [error.Detail] },
            detail: error.Detail,
            statusCode: StatusCodes.Status400BadRequest),
        AppErrorKind.Forbidden => Results.Problem(
            title: "Forbidden",
            detail: error.Detail,
            statusCode: StatusCodes.Status403Forbidden),
        AppErrorKind.NotFound => Results.Problem(
            title: "Not Found",
            detail: error.Detail,
            statusCode: StatusCodes.Status404NotFound),
        AppErrorKind.Conflict => Results.Problem(
            title: "Conflict",
            detail: error.Detail,
            statusCode: StatusCodes.Status409Conflict),
        AppErrorKind.TooManyRequests => Results.Problem(
            title: "Too Many Requests",
            detail: error.Detail,
            statusCode: StatusCodes.Status429TooManyRequests),
        _ => Results.Problem(
            title: "Internal Server Error",
            statusCode: StatusCodes.Status500InternalServerError)
    };
}
