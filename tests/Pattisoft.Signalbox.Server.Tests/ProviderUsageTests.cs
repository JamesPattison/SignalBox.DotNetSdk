using System.Net;
using AwesomeAssertions;
using OpenFeature.Model;
using Pattisoft.Signalbox.Server.Tests.Fakes;

namespace Pattisoft.Signalbox.Server.Tests;

[TestFixture]
public sealed class ProviderUsageTests
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(7); // Not 10 s: the request timeout arms 10 s timers too.

    private static EvaluationContext Bob => EvaluationContext.Builder().SetTargetingKey(DemoSnapshot.BobUserKey).Build();

    private static async Task<ProviderTestContext> StartAsync(bool sendUsage = true)
    {
        var context = new ProviderTestContext(sendUsage: sendUsage, usageInterval: Interval);
        context.Handler.ThenSnapshot(DemoSnapshot.Bytes, DemoSnapshot.Version).ThenStatus(HttpStatusCode.NotModified);
        await context.Provider.InitializeAsync(EvaluationContext.Empty);
        return context;
    }

    [Test]
    public async Task Resolve_ShouldCountByFlagAndVariation()
    {
        // Arrange
        await using var context = await StartAsync();
        var bob = await context.Provider.ResolveBooleanValueAsync(DemoSnapshot.CheckoutFlagKey, false, Bob);
        await context.Provider.ResolveBooleanValueAsync(DemoSnapshot.CheckoutFlagKey, false, Bob);

        // Act
        await context.Provider.ShutdownAsync();

        // Assert
        var report = context.Handler.UsageReports.Should().ContainSingle().Subject;
        report.Flags.Should().Equal((DemoSnapshot.CheckoutFlagKey, int.Parse(bob.Variant!, System.Globalization.CultureInfo.InvariantCulture), 2L));
    }

    [Test]
    public async Task Resolve_TypeMismatch_ShouldCountNullVariation()
    {
        // Arrange
        await using var context = await StartAsync();
        await context.Provider.ResolveIntegerValueAsync(DemoSnapshot.CheckoutFlagKey, 0, Bob);

        // Act
        await context.Provider.ShutdownAsync();

        // Assert
        context.Handler.UsageReports.Should().ContainSingle().Which.Flags.Should().Equal((DemoSnapshot.CheckoutFlagKey, (int?)null, 1L));
    }

    [Test]
    public async Task Resolve_UnknownFlag_ShouldNotCount()
    {
        // Arrange
        await using var context = await StartAsync();
        await context.Provider.ResolveBooleanValueAsync("no-such-flag", false, Bob);

        // Act
        await context.Provider.ShutdownAsync();

        // Assert
        context.Handler.UsageReports.Should().BeEmpty();
    }

    [Test]
    public async Task Reporter_ShouldPostOnIntervalWithServerKey()
    {
        // Arrange
        await using var context = await StartAsync();
        await context.Provider.ResolveBooleanValueAsync(DemoSnapshot.CheckoutFlagKey, false, Bob);

        // Act
        await context.Time.AdvancePastTimerAsync(Interval, occurrence: 1);
        await Eventually.HoldsAsync(() => context.Handler.UsageReports.Count == 1, "the report is sent");

        // Assert
        context.Handler.UsageReports[0].ServerKey.Should().Be(ProviderTestContext.TestServerKey);
        context.Handler.UsageReports[0].Flags.Should().ContainSingle().Which.Key.Should().Be(DemoSnapshot.CheckoutFlagKey);
    }

    [Test]
    public async Task Reporter_OnServerError_ShouldKeepCounts()
    {
        // Arrange
        await using var context = await StartAsync();
        context.Handler.ThenUsageStatus(HttpStatusCode.ServiceUnavailable);
        await context.Provider.ResolveBooleanValueAsync(DemoSnapshot.CheckoutFlagKey, false, Bob);
        await context.Time.AdvancePastTimerAsync(Interval, occurrence: 1);
        await Eventually.HoldsAsync(() => context.Handler.UsageReports.Count == 1, "the first report is sent");
        await context.Provider.ResolveBooleanValueAsync(DemoSnapshot.CheckoutFlagKey, false, Bob);

        // Act
        await context.Provider.ShutdownAsync();

        // Assert
        context.Handler.UsageReports.Should().HaveCount(2);
        context.Handler.UsageReports[1].Flags.Should().ContainSingle().Which.Count.Should().Be(2);
    }

    [Test]
    public async Task Reporter_On400_ShouldDropCounts()
    {
        // Arrange
        await using var context = await StartAsync();
        context.Handler.ThenUsageStatus(HttpStatusCode.BadRequest);
        await context.Provider.ResolveBooleanValueAsync(DemoSnapshot.CheckoutFlagKey, false, Bob);
        await context.Time.AdvancePastTimerAsync(Interval, occurrence: 1);
        await Eventually.HoldsAsync(() => context.Handler.UsageReports.Count == 1, "the first report is sent");

        // Act
        await context.Provider.ShutdownAsync();

        // Assert
        context.Handler.UsageReports.Should().ContainSingle("the refused counts were dropped, so shutdown had nothing to send");
    }

    [Test]
    public async Task Shutdown_ShouldFlushOnce()
    {
        // Arrange
        var context = await StartAsync();
        await context.Provider.ResolveBooleanValueAsync(DemoSnapshot.CheckoutFlagKey, false, Bob);

        // Act
        await context.Provider.ShutdownAsync();
        await context.DisposeAsync();

        // Assert
        context.Handler.UsageReports.Should().ContainSingle();
    }

    [Test]
    public async Task SendUsageFalse_ShouldNeverPost()
    {
        // Arrange
        await using var context = await StartAsync(sendUsage: false);
        await context.Provider.ResolveBooleanValueAsync(DemoSnapshot.CheckoutFlagKey, false, Bob);

        // Act
        context.Time.Advance(Interval * 3);
        await context.Provider.ShutdownAsync();

        // Assert
        context.Handler.UsageReports.Should().BeEmpty();
    }

    [Test]
    public async Task Resolve_ConcurrentReads_ShouldCountEveryRead()
    {
        // Arrange
        await using var context = await StartAsync();

        // Act
        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(async () =>
        {
            for (var read = 0; read < 10_000; read++)
            {
                await context.Provider.ResolveBooleanValueAsync(DemoSnapshot.CheckoutFlagKey, false, Bob);
            }
        })));
        await context.Provider.ShutdownAsync();

        // Assert
        context.Handler.UsageReports.SelectMany(report => report.Flags).Sum(flag => flag.Count).Should().Be(80_000);
    }
}
