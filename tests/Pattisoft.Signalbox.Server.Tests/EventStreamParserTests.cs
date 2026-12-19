using AwesomeAssertions;
using Pattisoft.Signalbox.Server.Refresh;

namespace Pattisoft.Signalbox.Server.Tests;

[TestFixture]
public sealed class EventStreamParserTests
{
    [Test]
    public void Parser_WithLfLines_ShouldDispatchOnBlankLine()
    {
        // Arrange
        var parser = new EventStreamParser();

        // Act
        var messages = parser.Push("event: changed\ndata: {\"version\":58}\n\n");

        // Assert
        messages.Should().Equal(new StreamMessage("changed", "{\"version\":58}"));
    }

    [Test]
    public void Parser_WithCrLfSplitAcrossChunks_ShouldDispatchOnce()
    {
        // Arrange: every CRLF is split between two chunks, the CR ending one and the LF starting the next.
        var parser = new EventStreamParser();
        var chunks = new[] { "event: changed\r", "\ndata: {\"version\":58}\r", "\n\r", "\n" };

        // Act
        var messages = chunks.SelectMany(parser.Push).ToList();

        // Assert
        messages.Should().Equal(new StreamMessage("changed", "{\"version\":58}"));
    }

    [Test]
    public void Parser_WithCommentsAndMultilineData_ShouldJoinDataAndSkipComments()
    {
        // Arrange
        var parser = new EventStreamParser();

        // Act
        var messages = parser.Push(": keep-alive\r\ndata:first\r\ndata: second\r\n\r\nevent: ping\rdata: {}\r\r");

        // Assert
        messages.Should().Equal(new StreamMessage("message", "first\nsecond"), new StreamMessage("ping", "{}"));
    }

    [Test]
    public void Parser_WithEventButNoData_ShouldNotDispatch()
    {
        // Arrange
        var parser = new EventStreamParser();

        // Act
        var messages = parser.Push("event: changed\n\n");

        // Assert
        messages.Should().BeEmpty();
    }
}
