using Microsoft.EntityFrameworkCore;
using Yuzuy.Application.Common;

namespace Yuzuy.Infrastructure.Persistence;

/// <summary>A SQL Server application lock, so it also holds across API replicas. It ends with the transaction.</summary>
public sealed class SqlLimitLock(YuzuyDbContext db) : ILimitLock
{
    public async Task<Result<T>> RunAsync<T>(Guid ownerId, Func<Task<Result<T>>> create, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var resource = $"limit:{ownerId:N}";
        // sp_getapplock reports a timeout or deadlock through a negative return code, not an error.
        await db.Database.ExecuteSqlAsync(
            $"""
             DECLARE @result int;
             EXEC @result = sp_getapplock @Resource = {resource}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
             IF @result < 0 THROW 50001, 'Could not take the limit lock.', 1;
             """,
            ct);

        var result = await create();
        if (result.IsSuccess)
        {
            await transaction.CommitAsync(ct);
        }

        return result;
    }
}
