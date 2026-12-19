using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

namespace Pattisoft.Signalbox.Server.Usage;

/// <summary>
/// Counts flag reads by flag and variation until the next report, without locks: a lookup costs a dictionary read and
/// an interlocked increment. At most 1,000 distinct pairs are kept; new ones beyond that are dropped until the next
/// report. A read that races a report may land in the next one.
/// </summary>
internal sealed class UsageCounter
{
    private const int MaxEntries = 1_000;

    /// <summary>The largest count the API accepts in one entry; a report with a larger one is refused whole.</summary>
    private const long MaxCount = 1_000_000;

    private ConcurrentDictionary<(string Key, int? Variation), StrongBox<long>> _entries = new();
    private int _size;

    /// <summary>Counts <paramref name="by"/> reads; a new pair is dropped when the counter is full.</summary>
    public void Count(string key, int? variation, long by = 1)
    {
        var entries = Volatile.Read(ref _entries);
        if (!entries.TryGetValue((key, variation), out var box))
        {
            if (Volatile.Read(ref _size) >= MaxEntries)
            {
                return;
            }

            box = entries.GetOrAdd((key, variation), _ =>
            {
                Interlocked.Increment(ref _size);
                return new StrongBox<long>();
            });
        }

        Interlocked.Add(ref box.Value, by);
    }

    /// <summary>Returns every count, each capped at 1,000,000, and starts counting afresh.</summary>
    public IReadOnlyList<UsageEntry> Take()
    {
        var taken = Interlocked.Exchange(ref _entries, new ConcurrentDictionary<(string Key, int? Variation), StrongBox<long>>());
        Interlocked.Exchange(ref _size, 0);
        return [.. taken.Select(pair => new UsageEntry(pair.Key.Key, pair.Key.Variation, Math.Min(Interlocked.Read(ref pair.Value.Value), MaxCount))).Where(entry => entry.Count > 0)];
    }

    /// <summary>Adds counts back after a report that may not have arrived.</summary>
    public void Restore(IEnumerable<UsageEntry> entries)
    {
        foreach (var entry in entries)
        {
            Count(entry.Key, entry.Variation, entry.Count);
        }
    }
}
