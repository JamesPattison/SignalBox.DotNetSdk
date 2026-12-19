using System.Net;
using AwesomeAssertions;
using OpenFeature.Model;
using Pattisoft.Signalbox.Server.Tests.Fakes;

namespace Pattisoft.Signalbox.Server.Tests;

[TestFixture]
public sealed class ProviderStreamingTests
{
    private static readonly TimeSpan OneSecond = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan TwoSeconds = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan Silence = TimeSpan.FromSeconds(45);
    private const string ChangedData = "{\"version\":58}";

    private ProviderTestContext _context = null!;

    [SetUp]
    public void SetUp()
    {
        _context = new ProviderTestContext(streaming: true);
        _context.Handler.ThenSnapshot(DemoSnapshot.Bytes, DemoSnapshot.Version);
    }

    [TearDown]
    public async Task TearDown() => await _context.DisposeAsync();

    /// <summary>Starts the provider; polls after the first download answer 304 unless the test queued other replies first.</summary>
    private async Task StartAsync(bool thenNotModified = true)
    {
        if (thenNotModified)
        {
            _context.Handler.ThenStatus(HttpStatusCode.NotModified);
        }

        await _context.Provider.InitializeAsync(EvaluationContext.Empty);
    }

    [Test]
    public async Task Stream_ShouldOpenWithServerKeyAndNoOrigin()
    {
        // Arrange
        _context.Handler.ThenStream();

        // Act
        await StartAsync();
        await Eventually.HoldsAsync(() => _context.Handler.StreamRequests == 1, "the stream opens");

        // Assert
        _context.Handler.Requests.Single(request => request.Path == FakeSignalboxHandler.StreamPath)
            .Should().Be(new SeenRequest("GET", FakeSignalboxHandler.StreamPath, ProviderTestContext.TestServerKey, null, HasOrigin: false));
    }

    [Test]
    public async Task Stream_Changed_ShouldPollAtOnce()
    {
        // Arrange
        var stream = _context.Handler.ThenStream();
        await StartAsync();
        await Eventually.HoldsAsync(() => _context.Handler.StreamRequests == 1, "the stream opens");

        // Act
        stream.SendEvent("changed", ChangedData);

        // Assert
        await Eventually.HoldsAsync(() => _context.Handler.SnapshotRequests == 2, "a changed notice polls without waiting for the interval");
    }

    [Test]
    public async Task Stream_ChangedDuringPoll_ShouldPollOnceMoreAfter()
    {
        // Arrange: the poll a notice starts is held in flight until the test releases it.
        var release = new TaskCompletionSource();
        _context.Handler.ThenSnapshotAsync(async _ =>
        {
            await release.Task;
            return new HttpResponseMessage(HttpStatusCode.NotModified);
        }).ThenStatus(HttpStatusCode.NotModified);
        var stream = _context.Handler.ThenStream();
        await StartAsync(thenNotModified: false);
        await Eventually.HoldsAsync(() => _context.Handler.StreamRequests == 1, "the stream opens");
        stream.SendEvent("changed", ChangedData);
        await Eventually.HoldsAsync(() => _context.Handler.SnapshotRequests == 2, "the first notice's poll is in flight");

        // Act
        stream.SendEvent("changed", "{\"version\":59}");
        stream.SendEvent("changed", "{\"version\":60}");
        await Task.Delay(100);
        release.SetResult();

        // Assert
        await Eventually.HoldsAsync(() => _context.Handler.SnapshotRequests == 3, "one more poll follows the one in flight");
        await Task.Delay(200);
        _context.Handler.SnapshotRequests.Should().Be(3, "notices during a poll queue one more poll, not one each");
    }

    [Test]
    public async Task Stream_Ends_ShouldReconnectAfter1sThen2s()
    {
        // Arrange
        var first = _context.Handler.ThenStream();
        var second = _context.Handler.ThenStream();
        await StartAsync();
        await Eventually.HoldsAsync(() => _context.Handler.StreamRequests == 1, "the stream opens");

        // Act
        first.End();
        await Eventually.HoldsAsync(() => _context.Time.TimersCreated(OneSecond) == 1, "a 1 s reconnect delay is armed");
        _context.Time.Advance(OneSecond - TimeSpan.FromMilliseconds(1));
        await Task.Delay(50);
        var beforeOneSecond = _context.Handler.StreamRequests;
        _context.Time.Advance(TimeSpan.FromMilliseconds(1));
        await Eventually.HoldsAsync(() => _context.Handler.StreamRequests == 2, "it reconnects after 1 s");
        second.End();
        await _context.Time.AdvancePastTimerAsync(TwoSeconds, occurrence: 1);

        // Assert
        beforeOneSecond.Should().Be(1);
        await Eventually.HoldsAsync(() => _context.Handler.StreamRequests == 3, "it reconnects again after 2 s");
    }

    [Test]
    public async Task Stream_401_ShouldStopStreamingForGoodAndKeepPolling()
    {
        // Arrange
        _context.Handler.ThenStreamStatus(HttpStatusCode.Unauthorized);

        // Act
        await StartAsync();
        await Eventually.HoldsAsync(() => _context.Handler.StreamRequests == 1, "the stream is tried");
        await _context.Time.AdvancePastTimerAsync(PollInterval, occurrence: 1);
        await Eventually.HoldsAsync(() => _context.Handler.SnapshotRequests == 2, "polling continues");
        await _context.Time.AdvancePastTimerAsync(PollInterval, occurrence: 2);
        await Eventually.HoldsAsync(() => _context.Handler.SnapshotRequests == 3, "polling continues");

        // Assert
        _context.Handler.StreamRequests.Should().Be(1, "a refused key never reconnects");
        _context.Time.TimersCreated(OneSecond).Should().Be(0, "no reconnect is scheduled");
    }

    [Test]
    public async Task Stream_SilentFor45s_ShouldReconnect()
    {
        // Arrange
        var silent = _context.Handler.ThenStream();
        _context.Handler.ThenStream();
        await StartAsync();
        await Eventually.HoldsAsync(() => _context.Handler.StreamRequests == 1, "the stream opens");

        // Act
        await _context.Time.AdvancePastTimerAsync(Silence, occurrence: 1);
        await Eventually.HoldsAsync(() => silent.Abandoned, "the silent stream is dropped");
        await _context.Time.AdvancePastTimerAsync(OneSecond, occurrence: 1);

        // Assert
        await Eventually.HoldsAsync(() => _context.Handler.StreamRequests == 2, "it reconnects after the back-off");
    }

    [Test]
    public async Task Stream_Heartbeats_ShouldKeepTheConnectionOpen()
    {
        // Arrange
        var stream = _context.Handler.ThenStream();
        await StartAsync();
        await Eventually.HoldsAsync(() => _context.Handler.StreamRequests == 1, "the stream opens");
        await Eventually.HoldsAsync(() => _context.Time.TimersCreated(Silence) == 1, "the watchdog is armed");

        // Act: a ping every 15 s for a minute.
        for (var i = 0; i < 4; i++)
        {
            _context.Time.Advance(TimeSpan.FromSeconds(15));
            stream.SendEvent("ping", "{}");
            await Task.Delay(20);
        }

        // Assert
        stream.Abandoned.Should().BeFalse();
        _context.Handler.StreamRequests.Should().Be(1);
    }

    [Test]
    public async Task Stream_Failure_ShouldNotChangeStatus()
    {
        // Arrange
        _context.Handler.ThenStreamStatus(HttpStatusCode.ServiceUnavailable).ThenStreamStatus(HttpStatusCode.InternalServerError);

        // Act
        await StartAsync();
        await Eventually.HoldsAsync(() => _context.Handler.StreamRequests == 1, "the stream is tried");
        await _context.Time.AdvancePastTimerAsync(OneSecond, occurrence: 1);
        await Eventually.HoldsAsync(() => _context.Handler.StreamRequests == 2, "it retries");

        // Assert
        _context.TakeEvents().Should().BeEmpty("stream trouble alone never changes status");
    }

    [Test]
    public async Task Streaming_False_ShouldNotOpenStream()
    {
        // Arrange
        await using var polling = new ProviderTestContext(streaming: false);
        polling.Handler.ThenSnapshot(DemoSnapshot.Bytes, DemoSnapshot.Version).ThenStatus(HttpStatusCode.NotModified);

        // Act
        await polling.Provider.InitializeAsync(EvaluationContext.Empty);
        await polling.Time.AdvancePastTimerAsync(PollInterval, occurrence: 1);
        await Eventually.HoldsAsync(() => polling.Handler.SnapshotRequests == 2, "polling runs");

        // Assert
        polling.Handler.StreamRequests.Should().Be(0);
    }
}
