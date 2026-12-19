using AwesomeAssertions;

namespace Pattisoft.Signalbox.Server.Tests;

[TestFixture]
public sealed class SignalboxServerOptionsTests
{
    private const string SecretServerKey = "sbs_this-must-never-appear-in-messages";

    [Test]
    public void Constructor_WithPollIntervalBelowOneSecond_ShouldThrow()
    {
        // Arrange
        var options = new SignalboxServerOptions { BaseUrl = ProviderTestContext.TestBaseUrl, ServerKey = SecretServerKey, PollInterval = TimeSpan.FromMilliseconds(999) };

        // Act
        var construct = () => new SignalboxServerProvider(options);

        // Assert
        construct.Should().Throw<ArgumentOutOfRangeException>().Which.ParamName.Should().Be(nameof(SignalboxServerOptions.PollInterval));
    }

    [Test]
    public void Options_UsageIntervalBelowOneSecond_ShouldThrow()
    {
        // Arrange
        var options = new SignalboxServerOptions { BaseUrl = ProviderTestContext.TestBaseUrl, ServerKey = SecretServerKey, UsageInterval = TimeSpan.FromMilliseconds(999) };

        // Act
        var construct = () => new SignalboxServerProvider(options);

        // Assert
        construct.Should().Throw<ArgumentOutOfRangeException>().Which.ParamName.Should().Be(nameof(SignalboxServerOptions.UsageInterval));
    }

    [Test]
    public void Options_UsageDefaults_ShouldBeOnEvery60Seconds()
    {
        // Arrange
        var options = new SignalboxServerOptions { BaseUrl = ProviderTestContext.TestBaseUrl, ServerKey = SecretServerKey };

        // Act
        var defaults = (options.SendUsage, options.UsageInterval);

        // Assert
        defaults.Should().Be((true, TimeSpan.FromSeconds(60)));
    }

    [Test]
    public void Constructor_WithDefaults_ShouldUseSpecDefaults()
    {
        // Arrange
        var options = new SignalboxServerOptions { BaseUrl = ProviderTestContext.TestBaseUrl, ServerKey = SecretServerKey };

        // Act
        var defaults = (options.PollInterval, options.Streaming, options.RequestTimeout);

        // Assert
        defaults.Should().Be((TimeSpan.FromSeconds(30), true, TimeSpan.FromSeconds(10)));
    }

    [TestCase(null, "BaseUrl")]
    [TestCase("relative/path", "BaseUrl")]
    [TestCase("ftp://signalbox.test/", "BaseUrl")]
    public void Constructor_WithInvalidBaseUrl_ShouldNameTheOption(string? baseUrl, string expectedParam)
    {
        // Arrange
        var options = new SignalboxServerOptions { BaseUrl = baseUrl is null ? null! : new Uri(baseUrl, UriKind.RelativeOrAbsolute), ServerKey = SecretServerKey };

        // Act
        var construct = () => new SignalboxServerProvider(options);

        // Assert
        construct.Should().Throw<ArgumentException>().Which.ParamName.Should().Be(expectedParam);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Constructor_WithMissingServerKey_ShouldThrow(string? serverKey)
    {
        // Arrange
        var options = new SignalboxServerOptions { BaseUrl = ProviderTestContext.TestBaseUrl, ServerKey = serverKey! };

        // Act
        var construct = () => new SignalboxServerProvider(options);

        // Assert
        construct.Should().Throw<ArgumentException>().Which.ParamName.Should().Be(nameof(SignalboxServerOptions.ServerKey));
    }

    [Test]
    public void Constructor_WithInvalidOptions_ShouldNotEchoServerKey()
    {
        // Arrange
        var badOptions = new[]
        {
            new SignalboxServerOptions { BaseUrl = null!, ServerKey = SecretServerKey },
            new SignalboxServerOptions { BaseUrl = ProviderTestContext.TestBaseUrl, ServerKey = SecretServerKey, PollInterval = TimeSpan.Zero },
            new SignalboxServerOptions { BaseUrl = ProviderTestContext.TestBaseUrl, ServerKey = SecretServerKey, RequestTimeout = TimeSpan.Zero },
            new SignalboxServerOptions { BaseUrl = ProviderTestContext.TestBaseUrl, ServerKey = " " + SecretServerKey + "\n" },
        };

        // Act
        var messages = badOptions.Select(options =>
        {
            try
            {
                _ = new SignalboxServerProvider(options);
                return "(no exception)";
            }
            catch (ArgumentException exception)
            {
                return exception.ToString();
            }
        }).ToList();

        // Assert
        messages.Should().AllSatisfy(message => message.Should().NotContain(SecretServerKey).And.NotBe("(no exception)"));
    }
}
