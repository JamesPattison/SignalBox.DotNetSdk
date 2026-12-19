using AwesomeAssertions;
using Pattisoft.Signalbox.Server.Tests.Fakes;
using Signalbox.Evaluation.Serialization;

namespace Pattisoft.Signalbox.Server.Tests;

[TestFixture]
public sealed class SnapshotFixtureTests
{
    [Test]
    public void Fixture_FromApi_ShouldDeserialize()
    {
        // Act
        var snapshot = FlagSnapshotJson.Deserialize(DemoSnapshot.Bytes);

        // Assert
        snapshot.Version.Should().Be(DemoSnapshot.Version);
        snapshot.Flags.Keys.Should().BeEquivalentTo(["banner-text", "beta-dashboard", "new-checkout"]);
        snapshot.Segments.Keys.Should().BeEquivalentTo(["beta-testers"]);
    }
}
