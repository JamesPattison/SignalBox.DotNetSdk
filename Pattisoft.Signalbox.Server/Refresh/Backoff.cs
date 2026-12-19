namespace Pattisoft.Signalbox.Server.Refresh;

/// <summary>Stream reconnect delays: 1 s, doubling, at most 30 s; <see cref="Reset"/> after a good connection.</summary>
internal sealed class Backoff
{
    private static readonly TimeSpan FirstDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan MaxDelay = TimeSpan.FromSeconds(30);

    private TimeSpan _delay = FirstDelay;

    /// <summary>The next delay; the one after is twice as long, up to the cap.</summary>
    public TimeSpan Next()
    {
        var delay = _delay;
        _delay = _delay * 2 > MaxDelay ? MaxDelay : _delay * 2;
        return delay;
    }

    /// <summary>Starts again at 1 s.</summary>
    public void Reset() => _delay = FirstDelay;
}
