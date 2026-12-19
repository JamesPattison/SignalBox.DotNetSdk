using AwesomeAssertions;
using Pattisoft.Signalbox.Server.Refresh;

namespace Pattisoft.Signalbox.Server.Tests;

[TestFixture]
public sealed class BackoffTests
{
    [Test]
    public void Next_ShouldStartAt1sAndDoubleUpTo30s()
    {
        // Arrange
        var backoff = new Backoff();

        // Act
        var delays = Enumerable.Range(0, 7).Select(_ => backoff.Next().TotalSeconds).ToList();

        // Assert
        delays.Should().Equal(1d, 2d, 4d, 8d, 16d, 30d, 30d);
    }

    [Test]
    public void Reset_ShouldStartAgainAt1s()
    {
        // Arrange
        var backoff = new Backoff();
        backoff.Next();
        backoff.Next();

        // Act
        backoff.Reset();

        // Assert
        backoff.Next().Should().Be(TimeSpan.FromSeconds(1));
    }
}
