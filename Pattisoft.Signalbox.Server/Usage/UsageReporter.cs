using System.Diagnostics.CodeAnalysis;

namespace Pattisoft.Signalbox.Server.Usage;

/// <summary>
/// Reports the counter every interval, and once more on shutdown. Reports carry at most 500 entries each. A report
/// worth retrying puts its counts and the unsent rest back; a refused one is dropped. Never throws into the host.
/// </summary>
internal sealed class UsageReporter(UsageCounter counter, UsageClient client, TimeSpan interval, TimeProvider time)
{
    private const int MaxEntriesPerReport = 500;

    /// <summary>Reports every interval until <paramref name="stopping"/> is cancelled.</summary>
    public async Task RunAsync(CancellationToken stopping)
    {
        try
        {
            while (!stopping.IsCancellationRequested)
            {
                await Task.Delay(interval, time, stopping).ConfigureAwait(false);
                await FlushAsync(stopping).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
            // Stopping; the provider flushes once more.
        }
    }

    /// <summary>
    /// Reports everything counted so far. Called by the interval loop, and by the provider only after that loop has
    /// ended, so never concurrently.
    /// </summary>
    [SuppressMessage("Design", "CA1031", Justification = "Usage reporting must never reach the host.")]
    public async Task FlushAsync(CancellationToken cancellationToken)
    {
        try
        {
            var entries = counter.Take();
            for (var start = 0; start < entries.Count; start += MaxEntriesPerReport)
            {
                var batch = entries.Skip(start).Take(MaxEntriesPerReport).ToList();
                UsageDelivery delivery;
                try
                {
                    delivery = await client.PostAsync(batch, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    delivery = UsageDelivery.Retry;
                }

                if (delivery == UsageDelivery.Retry)
                {
                    counter.Restore(entries.Skip(start));
                    return;
                }
            }
        }
        catch (Exception)
        {
            // Counts are telemetry: losing a report is better than disturbing the host.
        }
    }
}
