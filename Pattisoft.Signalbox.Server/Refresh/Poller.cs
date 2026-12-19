using System.Diagnostics.CodeAnalysis;
using System.Threading.Channels;

namespace Pattisoft.Signalbox.Server.Refresh;

/// <summary>
/// Runs a poll every interval, or at once when <see cref="RequestPoll"/> is called. Requests made while a poll is in
/// flight queue exactly one more poll, so a burst of change notices costs at most two requests.
/// </summary>
internal sealed class Poller(TimeSpan interval, TimeProvider time, Func<CancellationToken, Task> pollOnce)
{
    private readonly Channel<bool> _wake = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    /// <summary>Asks for a poll now (or right after the one in flight).</summary>
    public void RequestPoll() => _wake.Writer.TryWrite(true);

    /// <summary>Polls until <paramref name="stopping"/> is cancelled. Never throws except for that cancellation.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "Background refresh must never crash the host.")]
    public async Task RunAsync(CancellationToken stopping)
    {
        while (!stopping.IsCancellationRequested)
        {
            try
            {
                await WaitAsync(stopping).ConfigureAwait(false);
                await pollOnce(stopping).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stopping.IsCancellationRequested)
            {
                return;
            }
            catch (Exception)
            {
                // A failed poll is reported by pollOnce itself; wait for the next one.
            }
        }
    }

    private async Task WaitAsync(CancellationToken stopping)
    {
        using var waiting = CancellationTokenSource.CreateLinkedTokenSource(stopping);
        var elapsed = Task.Delay(interval, time, waiting.Token);
        var woken = _wake.Reader.WaitToReadAsync(waiting.Token).AsTask();
        await Task.WhenAny(elapsed, woken).ConfigureAwait(false);
        await waiting.CancelAsync().ConfigureAwait(false);
        stopping.ThrowIfCancellationRequested();
        _wake.Reader.TryRead(out _);
    }
}
