using AwesomeAssertions;
using Pattisoft.Signalbox.Server.Usage;

namespace Pattisoft.Signalbox.Server.Tests;

[TestFixture]
public sealed class UsageCounterTests
{
    [Test]
    public void Counter_ShouldCountByFlagAndVariation()
    {
        // Arrange
        var counter = new UsageCounter();

        // Act
        counter.Count("new-checkout", 0);
        counter.Count("new-checkout", 0);
        counter.Count("new-checkout", null);

        // Assert
        counter.Take().Should().BeEquivalentTo([new UsageEntry("new-checkout", 0, 2), new UsageEntry("new-checkout", null, 1)]);
    }

    [Test]
    public void Take_WithCountOverTheApiLimit_ShouldCapItAtOneMillion()
    {
        // Arrange
        var counter = new UsageCounter();
        counter.Count("busy-flag", 0, 2_500_000);

        // Act
        var entries = counter.Take();

        // Assert
        entries.Should().ContainSingle().Which.Count.Should().Be(1_000_000, "the API refuses a whole report with any count over 1,000,000");
    }

    [Test]
    public void Counter_BeyondCap_ShouldDropNewEntries()
    {
        // Arrange
        var counter = new UsageCounter();
        for (var index = 0; index < 1_000; index++)
        {
            counter.Count($"flag-{index}", 0);
        }

        // Act
        counter.Count("one-too-many", 0);
        counter.Count("flag-0", 0);

        // Assert
        var entries = counter.Take();
        entries.Should().HaveCount(1_000);
        entries.Should().NotContain(entry => entry.Key == "one-too-many");
        entries.Single(entry => entry.Key == "flag-0").Count.Should().Be(2);
    }

    [Test]
    public void Take_ShouldEmptyTheCounterAndFreeTheCap()
    {
        // Arrange
        var counter = new UsageCounter();
        for (var index = 0; index < 1_000; index++)
        {
            counter.Count($"flag-{index}", 0);
        }

        // Act
        counter.Take();
        counter.Count("after-take", 1);

        // Assert
        counter.Take().Should().Equal(new UsageEntry("after-take", 1, 1));
    }

    [Test]
    public void Restore_ShouldAddCountsBack()
    {
        // Arrange
        var counter = new UsageCounter();
        counter.Count("new-checkout", 0);
        var taken = counter.Take();
        counter.Count("new-checkout", 0);

        // Act
        counter.Restore(taken);

        // Assert
        counter.Take().Should().Equal(new UsageEntry("new-checkout", 0, 2));
    }
}
