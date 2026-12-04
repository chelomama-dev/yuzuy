namespace Yuzuy.Application.Common;

public enum AppErrorKind
{
    Validation,
    Forbidden,
    NotFound,
    Conflict,
    TooManyRequests
}

public sealed record AppError(
    AppErrorKind Kind,
    string Detail,
    IReadOnlyDictionary<string, string[]>? ValidationErrors = null)
{
    public static AppError Validation(string field, string message) =>
        new(AppErrorKind.Validation, message, new Dictionary<string, string[]> { [field] = [message] });

    public static AppError Validation(IReadOnlyDictionary<string, string[]> errors) =>
        new(AppErrorKind.Validation, "One or more validation errors occurred.", errors);

    public static AppError Forbidden(string detail = "You do not have permission to perform this action.") =>
        new(AppErrorKind.Forbidden, detail);

    public static AppError NotFound(string detail) =>
        new(AppErrorKind.NotFound, detail);

    public static AppError Conflict(string detail) =>
        new(AppErrorKind.Conflict, detail);

    public static AppError TooManyRequests(string detail) =>
        new(AppErrorKind.TooManyRequests, detail);
}

public readonly record struct Result(AppError? Error)
{
    public bool IsSuccess => Error is null;

    public static Result Success() => new((AppError?)null);

    public static Result Failure(AppError error) => new(error);
}

public readonly record struct Result<T>(T? Value, AppError? Error)
{
    public bool IsSuccess => Error is null;

    public static Result<T> Success(T value) => new(value, null);

    public static Result<T> Failure(AppError error) => new(default, error);
}
