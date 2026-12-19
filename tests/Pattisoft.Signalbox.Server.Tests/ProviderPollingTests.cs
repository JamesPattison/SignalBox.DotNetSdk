using System.Net;
using AwesomeAssertions;
using OpenFeature.Constant;
using OpenFeature.Model;
using Pattisoft.Signalbox.Server.Tests.Fakes;

namespace Pattisoft.Signalbox.Server.Tests;

[TestFixture]
public sealed class ProviderPollingTests
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(30);

    private static EvaluationContext Bob => EvaluationContext.Builder().SetTargetingKey(DemoSnapshot.BobUserKey).Build();

    private static async Task<ProviderTestContext> StartAsync(Action<FakeSignalboxHandler> thenReplies)
    {
        var context = new ProviderTestContext();
        context.Handler.ThenSnapshot(DemoSnapshot.Bytes, DemoSnapshot.Version);
        thenReplies(context.Handler);
        await context.Provider.InitializeAsync(EvaluationContext.Empty);
        return context;
    }

    [Test]
    public async Task Poll_After30s_ShouldSendIfNoneMatchAndKeepSnapshotOn304()
    {
        // Arrange
        await using var context = await StartAsync(handler => handler.ThenStatus(HttpStatusCode.NotModified));

        // Act
        await context.Time.AdvancePastTimerAsync(PollInterval, occurrence: 1);
        await Eventually.HoldsAsync(() => context.Handler.SnapshotRequests == 2, "the poll is sent");
        var bob = await context.Provider.ResolveBooleanValueAsync(DemoSnapshot.CheckoutFlagKey, false, Bob);

        // Assert
        context.Handler.Requests[1].IfNoneMatch.Should().Be($"W/\"{DemoSnapshot.Version}\"");
        bob.Value.Should().BeTrue("a 304 keeps the snapshot");
        context.TakeEvents().Should().BeEmpty();
    }

    [Test]
    public async Task Poll_WithNewSnapshot_ShouldEmitConfigurationChangedWithChangedKeys()
    {
        // Arrange
        await using var context = await StartAsync(handler => handler.ThenSnapshot(DemoSnapshotEdits.CheckoutOffAndDashboardDeleted(), DemoSnapshotEdits.ChangedVersion));

        // Act
        await context.Time.AdvancePastTimerAsync(PollInterval, occurrence: 1);
        await Eventually.HoldsAsync(() => context.Provider.GetEventChannel().Reader.Count > 0, "an event is emitted");
        var events = context.TakeEvents();
        var bob = await context.Provider.ResolveBooleanValueAsync(DemoSnapshot.CheckoutFlagKey, true, Bob);

        // Assert
        events.Should().ContainSingle().Which.Type.Should().Be(ProviderEventTypes.ProviderConfigurationChanged);
        events[0].FlagsChanged.Should().Equal("beta-dashboard", DemoSnapshot.CheckoutFlagKey);
        (bob.Value, bob.Reason).Should().Be((false, "OFF"));
    }

    [Test]
    public async Task Poll_Failing_ShouldEmitStaleOnceAndKeepServingThenReadyOnRecovery()
    {
        // Arrange
        await using var context = await StartAsync(handler => handler
            .ThenNetworkFailure()
            .ThenStatus(HttpStatusCode.ServiceUnavailable)
            .ThenStatus(HttpStatusCode.NotModified));

        // Act
        await context.Time.AdvancePastTimerAsync(PollInterval, occurrence: 1);
        await Eventually.HoldsAsync(() => context.Provider.GetEventChannel().Reader.Count > 0, "the first failure is reported");
        var afterFirstFailure = context.TakeEvents();
        await context.Time.AdvancePastTimerAsync(PollInterval, occurrence: 2);
        await Eventually.HoldsAsync(() => context.Handler.SnapshotRequests == 3, "the second poll is sent");
        var bobWhileStale = await context.Provider.ResolveBooleanValueAsync(DemoSnapshot.CheckoutFlagKey, false, Bob);
        await context.Time.AdvancePastTimerAsync(PollInterval, occurrence: 3);
        await Eventually.HoldsAsync(() => context.Provider.GetEventChannel().Reader.Count > 0, "the recovery is reported");
        var afterRecovery = context.TakeEvents();

        // Assert
        afterFirstFailure.Select(payload => payload.Type).Should().Equal(ProviderEventTypes.ProviderStale);
        bobWhileStale.Value.Should().BeTrue("the last snapshot keeps serving");
        afterRecovery.Select(payload => payload.Type).Should().Equal(ProviderEventTypes.ProviderReady);
    }

    [Test]
    public async Task Shutdown_ShouldStopPollingAndStreaming()
    {
        // Arrange
        await using var context = new ProviderTestContext(streaming: true);
        context.Handler.ThenSnapshot(DemoSnapshot.Bytes, DemoSnapshot.Version);
        var stream = context.Handler.ThenStream();
        await context.Provider.InitializeAsync(EvaluationContext.Empty);
        await Eventually.HoldsAsync(() => context.Handler.StreamRequests == 1, "the stream opens");

        // Act
        await context.Provider.ShutdownAsync();
        context.Time.Advance(TimeSpan.FromMinutes(5));
        await Task.Delay(100);

        // Assert
        context.Handler.SnapshotRequests.Should().Be(1);
        context.Handler.StreamRequests.Should().Be(1);
        stream.Abandoned.Should().BeTrue("the open stream is closed");
    }

    [Test]
    public async Task Initialize_AfterShutdown_ShouldRefreshAgain()
    {
        // Arrange: OpenFeature shuts a provider down when another replaces it, and initializes it again if it comes back.
        await using var context = await StartAsync(handler => handler.ThenStatus(HttpStatusCode.NotModified));
        await context.Provider.ShutdownAsync();
        context.Handler.ThenSnapshot(DemoSnapshotEdits.CheckoutOffAndDashboardDeleted(), DemoSnapshotEdits.ChangedVersion);

        var pollTimersBefore = context.Time.TimersCreated(PollInterval);

        // Act
        await context.Provider.InitializeAsync(EvaluationContext.Empty);
        context.Handler.ThenStatus(HttpStatusCode.NotModified);
        await context.Time.AdvancePastTimerAsync(PollInterval, occurrence: pollTimersBefore + 1);

        // Assert
        await Eventually.HoldsAsync(() => context.Handler.SnapshotRequests == 3, "polling runs again after re-initialization");
    }
}
