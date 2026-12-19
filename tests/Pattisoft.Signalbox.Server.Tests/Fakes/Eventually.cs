namespace Pattisoft.Signalbox.Server.Tests.Fakes;

/// <summary>Waits, in real time, for background work started by a fake-time advance to finish.</summary>
internal static class Eventually
{
    /// <summary>Returns when <paramref name="condition"/> holds; fails after five seconds.</summary>
    public static async Task HoldsAsync(Func<bool> condition, string because)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                Assert.Fail($"Timed out waiting: {because}");
            }

            await Task.Delay(10);
        }
    }
}
