using AwesomeAssertions;
using OpenFeature.Constant;
using OpenFeature.Model;
using Pattisoft.Signalbox.Server.Tests.Fakes;

namespace Pattisoft.Signalbox.Server.Tests;

[TestFixture]
public sealed class ProviderResolutionTests
{
    private ProviderTestContext _context = null!;

    [SetUp]
    public async Task SetUp()
    {
        _context = new ProviderTestContext();
        _context.Handler.ThenSnapshot(DemoSnapshot.Bytes, DemoSnapshot.Version);
        await _context.Provider.InitializeAsync(EvaluationContext.Empty);
    }

    [TearDown]
    public async Task TearDown() => await _context.DisposeAsync();

    private static EvaluationContext User(string userKey) => EvaluationContext.Builder().SetTargetingKey(userKey).Build();

    [Test]
    public void Initialize_ShouldFetchSnapshotWithServerKeyAndNoOrigin()
    {
        // Act
        var requests = _context.Handler.Requests;

        // Assert
        requests.Should().ContainSingle().Which.Should().Be(new SeenRequest("GET", "/sdk/v1/snapshot", ProviderTestContext.TestServerKey, null, HasOrigin: false));
    }

    [Test]
    public void GetMetadata_ShouldBeNamedSignalbox()
    {
        // Act
        var name = _context.Provider.GetMetadata()?.Name;

        // Assert
        name.Should().Be("Signalbox");
    }

    [Test]
    public async Task ResolveBoolean_ShouldEvaluateLocallyWithoutRequest()
    {
        // Act
        for (var i = 0; i < 100; i++)
        {
            await _context.Provider.ResolveBooleanValueAsync(DemoSnapshot.CheckoutFlagKey, false, User($"user-{i}"));
        }

        // Assert
        _context.Handler.Requests.Should().HaveCount(1, "only the initial snapshot download goes to the API");
    }

    [Test]
    public async Task ResolveBoolean_ForBobAndAlice_ShouldMatchRollout()
    {
        // Act
        var bob = await _context.Provider.ResolveBooleanValueAsync(DemoSnapshot.CheckoutFlagKey, false, User(DemoSnapshot.BobUserKey));
        var alice = await _context.Provider.ResolveBooleanValueAsync(DemoSnapshot.CheckoutFlagKey, true, User(DemoSnapshot.AliceUserKey));

        // Assert
        (bob.Value, alice.Value).Should().Be((true, false), "the API's evaluate endpoint serves Bob true and Alice false");
    }

    [Test]
    public async Task Resolve_ShouldPassVariantAndReason()
    {
        // Act
        var bob = await _context.Provider.ResolveBooleanValueAsync(DemoSnapshot.CheckoutFlagKey, false, User(DemoSnapshot.BobUserKey));

        // Assert
        (bob.FlagKey, bob.Variant, bob.Reason, bob.ErrorType).Should().Be((DemoSnapshot.CheckoutFlagKey, "0", "FALLTHROUGH", ErrorType.None));
    }

    [Test]
    public async Task ResolveString_ShouldServeTheBanner()
    {
        // Act
        var banner = await _context.Provider.ResolveStringValueAsync(DemoSnapshot.BannerFlagKey, "fallback", User(DemoSnapshot.BobUserKey));

        // Assert
        banner.Value.Should().Be("Welcome to Signalbox");
    }

    [Test]
    public async Task ResolveStructure_ShouldServeAnyJsonAsValue()
    {
        // Act
        var banner = await _context.Provider.ResolveStructureValueAsync(DemoSnapshot.BannerFlagKey, new Value("fallback"), User(DemoSnapshot.BobUserKey));

        // Assert
        banner.Value.AsString.Should().Be("Welcome to Signalbox");
    }

    [Test]
    public async Task Resolve_WithUnknownFlag_ShouldReturnDefaultWithFlagNotFound()
    {
        // Act
        var result = await _context.Provider.ResolveBooleanValueAsync("no-such-flag", true, User(DemoSnapshot.BobUserKey));

        // Assert
        (result.Value, result.ErrorType, result.Reason).Should().Be((true, ErrorType.FlagNotFound, Reason.Error));
    }

    [Test]
    public async Task Resolve_WithWrongType_ShouldReturnDefaultWithTypeMismatch()
    {
        // Act
        var asString = await _context.Provider.ResolveStringValueAsync(DemoSnapshot.CheckoutFlagKey, "fallback", User(DemoSnapshot.BobUserKey));
        var asInteger = await _context.Provider.ResolveIntegerValueAsync(DemoSnapshot.BannerFlagKey, 7, User(DemoSnapshot.BobUserKey));
        var asDouble = await _context.Provider.ResolveDoubleValueAsync(DemoSnapshot.CheckoutFlagKey, 1.5, User(DemoSnapshot.BobUserKey));

        // Assert
        (asString.Value, asString.ErrorType).Should().Be(("fallback", ErrorType.TypeMismatch));
        (asInteger.Value, asInteger.ErrorType).Should().Be((7, ErrorType.TypeMismatch));
        (asDouble.Value, asDouble.ErrorType).Should().Be((1.5, ErrorType.TypeMismatch));
    }

    [Test]
    public async Task Resolve_WithoutTargetingKey_ShouldReturnDefaultWithTargetingKeyMissing()
    {
        // Arrange
        var noKey = EvaluationContext.Builder().Set("country", "GB").Build();

        // Act
        var withoutKey = await _context.Provider.ResolveBooleanValueAsync(DemoSnapshot.CheckoutFlagKey, true, noKey);
        var withoutContext = await _context.Provider.ResolveBooleanValueAsync(DemoSnapshot.CheckoutFlagKey, true, null);

        // Assert
        (withoutKey.Value, withoutKey.ErrorType).Should().Be((true, ErrorType.TargetingKeyMissing));
        (withoutContext.Value, withoutContext.ErrorType).Should().Be((true, ErrorType.TargetingKeyMissing));
    }
}
