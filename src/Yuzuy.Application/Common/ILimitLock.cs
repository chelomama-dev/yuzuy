namespace Yuzuy.Application.Common;

/// <summary>
/// Makes "check, then write" atomic for one user or team, so requests sent in parallel can't get past a limit
/// (ADR 0012) or leave a team without an admin.
/// </summary>
public interface ILimitLock
{
    /// <summary>
    /// Runs <paramref name="create"/> in a transaction while holding the lock of <paramref name="ownerId"/> (the user or
    /// team the limit belongs to). Commits only if it succeeds.
    /// </summary>
    Task<Result<T>> RunAsync<T>(Guid ownerId, Func<Task<Result<T>>> create, CancellationToken ct);
}
