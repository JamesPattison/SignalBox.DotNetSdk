using AwesomeAssertions;
using OpenFeature;
using OpenFeature.Constant;
using OpenFeature.Model;
using Pattisoft.Signalbox.Server.Tests.Fakes;

namespace Pattisoft.Signalbox.Server.Tests;

[TestFixture]
public sealed class ProviderStartupTests
{
    private static EvaluationContext Bob => EvaluationContext.Builder().SetTargetingKey(DemoSnapshot.BobUserKey).Build();

    [Test]
    public async Task Initialize_WhenApiDown_ShouldServeDefaultsThenBecomeReady()
    {
        // Arrange: the first download fails; the next one, a poll interval later, succeeds.
        await using var context = new ProviderTestContext();
        context.Handler.ThenNetworkFailure().ThenSnapshot(DemoSnapshot.Bytes, DemoSnapshot.Version);
        var domain = $"startup-{Guid.NewGuid():N}";
        var setProvider = async () => await Api.Instance.SetProviderAsync(domain, context.Provider);
        var client = Api.Instance.GetClient(domain);

        // Act
        await setProvider.Should().NotThrowAsync("the provider never throws into the application");
        var whileDown = await client.GetBooleanDetailsAsync(DemoSnapshot.CheckoutFlagKey, false, Bob);
        var statusWhileDown = client.ProviderStatus;
        await context.Time.AdvancePastTimerAsync(TimeSpan.FromSeconds(30), occurrence: 1);
        await Eventually.HoldsAsync(() => client.ProviderStatus == ProviderStatus.Ready, "the provider becomes Ready after a successful retry");
        var afterRecovery = await client.GetBooleanDetailsAsync(DemoSnapshot.CheckoutFlagKey, false, Bob);

        // Assert
        statusWhileDown.Should().Be(ProviderStatus.Error);
        (whileDown.Value, whileDown.ErrorType).Should().Be((false, ErrorType.ProviderNotReady));
        (afterRecovery.Value, afterRecovery.ErrorType).Should().Be((true, ErrorType.None));
    }

    [Test]
    public async Task Resolve_BeforeInitialize_ShouldReturnDefaultWithProviderNotReady()
    {
        // Arrange
        await using var context = new ProviderTestContext();

        // Act
        var result = await context.Provider.ResolveBooleanValueAsync(DemoSnapshot.CheckoutFlagKey, true, Bob);

        // Assert
        (result.Value, result.ErrorType, result.Reason).Should().Be((true, ErrorType.ProviderNotReady, Reason.Error));
        context.Handler.Requests.Should().BeEmpty();
    }
}
