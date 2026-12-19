using Microsoft.Extensions.Time.Testing;

namespace Pattisoft.Signalbox.Server.Tests.Fakes;

/// <summary>
/// Fake time that also records each timer's due time, so a test can wait until the provider has armed the timer it
/// is about to advance past (a poll interval, a back-off delay, the silence watchdog) instead of racing it.
/// </summary>
internal sealed class RecordingTimeProvider : FakeTimeProvider
{
    private readonly List<TimeSpan> _dueTimes = [];
    private readonly Lock _gate = new();

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        // Record only once the timer is registered, so a test that sees it can advance past it without a race.
        var timer = base.CreateTimer(callback, state, dueTime, period);
        lock (_gate)
        {
            _dueTimes.Add(dueTime);
        }

        return timer;
    }

    /// <summary>How many timers have been created with <paramref name="dueTime"/>.</summary>
    public int TimersCreated(TimeSpan dueTime)
    {
        lock (_gate)
        {
            return _dueTimes.Count(candidate => candidate == dueTime);
        }
    }

    /// <summary>Waits until the <paramref name="occurrence"/>th timer due after <paramref name="dueTime"/> exists, then advances past it.</summary>
    public async Task AdvancePastTimerAsync(TimeSpan dueTime, int occurrence)
    {
        await Eventually.HoldsAsync(() => TimersCreated(dueTime) >= occurrence, $"timer #{occurrence} of {dueTime} is armed");
        Advance(dueTime);
    }
}
