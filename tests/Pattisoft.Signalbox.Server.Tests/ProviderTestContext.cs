using OpenFeature.Model;
using Pattisoft.Signalbox.Server.Tests.Fakes;

namespace Pattisoft.Signalbox.Server.Tests;

/// <summary>A provider wired to a fake API and fake time, with streaming off unless a test turns it on.</summary>
internal sealed class ProviderTestContext : IAsyncDisposable
{
    /// <summary>The made-up server key every test uses.</summary>
    public const string TestServerKey = "sbs_test-server-key-not-real";

    /// <summary>The fake API's base URL.</summary>
    public static readonly Uri TestBaseUrl = new("http://signalbox.test/");

    public ProviderTestContext(bool streaming = false, bool sendUsage = true, TimeSpan? usageInterval = null)
    {
        Provider = new SignalboxServerProvider(new SignalboxServerOptions
        {
            BaseUrl = TestBaseUrl,
            ServerKey = TestServerKey,
            Streaming = streaming,
            SendUsage = sendUsage,
            UsageInterval = usageInterval ?? TimeSpan.FromSeconds(60),
            HttpClient = new HttpClient(Handler),
            TimeProvider = Time,
        });
    }

    /// <summary>The fake API.</summary>
    public FakeSignalboxHandler Handler { get; } = new();

    /// <summary>The fake clock; advancing it runs the provider's timers.</summary>
    public RecordingTimeProvider Time { get; } = new();

    /// <summary>The provider under test.</summary>
    public SignalboxServerProvider Provider { get; }

    /// <summary>The provider's events so far, oldest first; reading removes them.</summary>
    public List<ProviderEventPayload> TakeEvents()
    {
        var events = new List<ProviderEventPayload>();
        while (Provider.GetEventChannel().Reader.TryRead(out var item))
        {
            events.Add((ProviderEventPayload)item);
        }

        return events;
    }

    public async ValueTask DisposeAsync()
    {
        await Provider.DisposeAsync();
        Handler.Dispose();
    }
}
