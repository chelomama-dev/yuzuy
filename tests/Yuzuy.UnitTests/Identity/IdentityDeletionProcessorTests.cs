using Microsoft.Extensions.Logging.Abstractions;
using Yuzuy.Application.Me.IdentityDeletions;

namespace Yuzuy.UnitTests.Identity;

public sealed class IdentityDeletionProcessorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Success_DeletesTheUser_AndRemovesTheRow()
    {
        var oid = Guid.NewGuid();
        var queue = new FakeQueue(new ClaimedIdentityDeletion(Guid.NewGuid(), oid.ToString(), 0));
        var directory = new FakeDirectory();

        var claimed = await Processor(queue, directory).ProcessBatchAsync(CancellationToken.None);

        Assert.Equal(1, claimed);
        Assert.Equal(oid, Assert.Single(directory.Deleted));
        Assert.Single(queue.Removed);
        Assert.Empty(queue.Retried);
        Assert.Equal(Now + IdentityDeletionProcessor.Lease, queue.LeaseUntil);
    }

    [Fact]
    public async Task Failure_KeepsTheRow_AndRetriesWithBackoff()
    {
        var id = Guid.NewGuid();
        var queue = new FakeQueue(new ClaimedIdentityDeletion(id, Guid.NewGuid().ToString(), 2));
        var directory = new FakeDirectory { Error = new HttpRequestException("boom") };

        await Processor(queue, directory).ProcessBatchAsync(CancellationToken.None);

        Assert.Empty(queue.Removed);
        var (retriedId, attempts, nextAttempt) = Assert.Single(queue.Retried);
        Assert.Equal(id, retriedId);
        Assert.Equal(3, attempts);
        Assert.Equal(Now + TimeSpan.FromMinutes(4), nextAttempt);
    }

    [Fact]
    public async Task NonGuidOid_IsDropped_WithoutCallingGraph()
    {
        var queue = new FakeQueue(new ClaimedIdentityDeletion(Guid.NewGuid(), "not-a-guid", 0));
        var directory = new FakeDirectory();

        await Processor(queue, directory).ProcessBatchAsync(CancellationToken.None);

        Assert.Empty(directory.Deleted);
        Assert.Single(queue.Removed);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(5, 16)]
    [InlineData(9, 256)]
    [InlineData(10, 360)]
    [InlineData(1000, 360)]
    public void RetryDelay_DoublesFromOneMinute_UpToSixHours(int attempts, int expectedMinutes) =>
        Assert.Equal(TimeSpan.FromMinutes(expectedMinutes), IdentityDeletionProcessor.RetryDelay(attempts));

    private static IdentityDeletionProcessor Processor(FakeQueue queue, FakeDirectory directory) =>
        new(queue, directory, new FixedTimeProvider(Now), NullLogger<IdentityDeletionProcessor>.Instance);

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class FakeDirectory : IIdentityDirectory
    {
        public Exception? Error { get; init; }
        public List<Guid> Deleted { get; } = [];

        public Task DeleteUserAsync(Guid entraOid, CancellationToken ct)
        {
            if (Error is not null)
            {
                throw Error;
            }

            Deleted.Add(entraOid);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeQueue(params ClaimedIdentityDeletion[] due) : IIdentityDeletionQueue
    {
        public DateTimeOffset? LeaseUntil { get; private set; }
        public List<Guid> Removed { get; } = [];
        public List<(Guid Id, int Attempts, DateTimeOffset NextAttempt)> Retried { get; } = [];

        public void Enqueue(string entraOid, DateTimeOffset nowUtc) => throw new NotSupportedException();

        public Task<IReadOnlyList<ClaimedIdentityDeletion>> ClaimDueAsync(
            int max, DateTimeOffset nowUtc, DateTimeOffset leaseUntilUtc, CancellationToken ct)
        {
            LeaseUntil = leaseUntilUtc;
            return Task.FromResult<IReadOnlyList<ClaimedIdentityDeletion>>(due.Take(max).ToList());
        }

        public Task RemoveAsync(Guid id, DateTimeOffset leaseUntilUtc, CancellationToken ct)
        {
            Removed.Add(id);
            return Task.CompletedTask;
        }

        public Task RetryLaterAsync(
            Guid id, int attempts, DateTimeOffset nextAttemptAtUtc, DateTimeOffset leaseUntilUtc, CancellationToken ct)
        {
            Retried.Add((id, attempts, nextAttemptAtUtc));
            return Task.CompletedTask;
        }
    }
}
