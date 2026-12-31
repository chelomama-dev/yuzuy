using System.Net;

namespace Yuzuy.Application.Checks;

/// <summary>Addresses that one Spanish operator is blocking right now.</summary>
public sealed record OperatorBlocks(string Operator, IReadOnlySet<IPAddress> Addresses, IReadOnlyList<IPNetwork> Networks)
{
    public bool Contains(IPAddress address) => Addresses.Contains(address) || Networks.Any(n => n.Contains(address));
}

/// <summary>What a check learned about blocks. <see cref="Operators"/> is null when the list can't tell.</summary>
/// <param name="WasReachable">The monitor worked and wasn't blocked before this check, so a block now is news.</param>
public sealed record SpainBlockUpdate(IReadOnlyList<string>? Operators, bool WasReachable);

/// <summary>
/// Which addresses Spanish operators block, usually during football matches by court order. They are shared CDN
/// addresses, so sites that have nothing to do with football go down for visitors in Spain, while our checks, which run
/// from France, keep passing. The worker refreshes it; in the API it stays inactive.
/// </summary>
public sealed class SpainBlockList(TimeProvider clock)
{
    /// <summary>After this long without a successful refresh the answer is "unknown", never "not blocked".</summary>
    public static readonly TimeSpan MaxAge = TimeSpan.FromMinutes(20);

    private volatile Snapshot? _snapshot;
    private volatile OwnBlock? _lastOwnBlock;

    /// <summary>Whether this process follows the list at all.</summary>
    public bool IsActive => _snapshot is not null;

    /// <param name="blocks">One entry per operator, also for those that block nothing.</param>
    /// <param name="ownApiAddresses">Where our own API resolves; heartbeat pings go there.</param>
    public void Replace(IReadOnlyList<OperatorBlocks> blocks, IReadOnlyCollection<IPAddress> ownApiAddresses)
    {
        var now = clock.GetUtcNow();
        _snapshot = new Snapshot(blocks, now);
        if (OperatorsBlocking(ownApiAddresses) is { Count: > 0 } operators)
        {
            _lastOwnBlock = new OwnBlock(operators, now);
        }
    }

    /// <summary>The operators that block any of the addresses; null when unknown.</summary>
    public IReadOnlyList<string>? OperatorsBlocking(IReadOnlyCollection<IPAddress> addresses)
    {
        if (addresses.Count == 0 || _snapshot is not { } snapshot || clock.GetUtcNow() - snapshot.UpdatedAtUtc > MaxAge)
        {
            return null;
        }

        return snapshot.Blocks.Where(b => addresses.Any(b.Contains)).Select(b => b.Operator).ToList();
    }

    /// <summary>The operators last seen blocking our own API, if that was at or after <paramref name="sinceUtc"/>.</summary>
    public IReadOnlyList<string> OwnApiBlockedSince(DateTimeOffset sinceUtc) =>
        _lastOwnBlock is { } own && own.SeenAtUtc >= sinceUtc ? own.Operators : [];

    private sealed record Snapshot(IReadOnlyList<OperatorBlocks> Blocks, DateTimeOffset UpdatedAtUtc);

    private sealed record OwnBlock(IReadOnlyList<string> Operators, DateTimeOffset SeenAtUtc);
}
