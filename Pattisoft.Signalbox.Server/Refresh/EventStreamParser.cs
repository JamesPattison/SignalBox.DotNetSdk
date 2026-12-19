using System.Text;

namespace Pattisoft.Signalbox.Server.Refresh;

/// <summary>
/// Turns <c>text/event-stream</c> text into messages, per the HTML spec's line rules: lines end with LF, CRLF or CR
/// (a CRLF may be split across chunks), <c>:</c> lines are comments, one leading space is stripped from values, and
/// a blank line dispatches a message that has data. <c>id</c> and <c>retry</c> are ignored: the provider manages
/// its own reconnects.
/// </summary>
internal sealed class EventStreamParser
{
    private readonly StringBuilder _buffer = new();
    private readonly List<string> _data = [];
    private bool _skipLeadingLf;
    private string _event = string.Empty;

    /// <summary>Adds decoded text; returns the messages it completed.</summary>
    public IReadOnlyList<StreamMessage> Push(string chunk)
    {
        _buffer.Append(chunk);
        var messages = new List<StreamMessage>();
        while (NextLine() is { } line)
        {
            if (Take(line) is { } message)
            {
                messages.Add(message);
            }
        }

        return messages;
    }

    private string? NextLine()
    {
        // A CR that ended the previous text may be the first half of a CRLF: drop the LF if it is next. Only decide
        // once more text has arrived, or a CRLF split across three chunks would read as an extra blank line.
        if (_skipLeadingLf && _buffer.Length > 0)
        {
            if (_buffer[0] == '\n')
            {
                _buffer.Remove(0, 1);
            }

            _skipLeadingLf = false;
        }

        var end = IndexOfLineBreak();
        if (end == -1)
        {
            return null;
        }

        var line = _buffer.ToString(0, end);
        var isCr = _buffer[end] == '\r';
        var crlf = isCr && end + 1 < _buffer.Length && _buffer[end + 1] == '\n';
        _skipLeadingLf = isCr && end + 1 == _buffer.Length;
        _buffer.Remove(0, end + (crlf ? 2 : 1));
        return line;
    }

    private int IndexOfLineBreak()
    {
        for (var i = 0; i < _buffer.Length; i++)
        {
            if (_buffer[i] is '\r' or '\n')
            {
                return i;
            }
        }

        return -1;
    }

    private StreamMessage? Take(string line)
    {
        if (line.Length == 0)
        {
            return Dispatch();
        }

        if (line[0] == ':')
        {
            return null;
        }

        var colon = line.IndexOf(':', StringComparison.Ordinal);
        var field = colon == -1 ? line : line[..colon];
        var raw = colon == -1 ? string.Empty : line[(colon + 1)..];
        var value = raw.StartsWith(' ') ? raw[1..] : raw;
        if (field == "event")
        {
            _event = value;
        }
        else if (field == "data")
        {
            _data.Add(value);
        }

        return null;
    }

    private StreamMessage? Dispatch()
    {
        var message = _data.Count == 0 ? null : new StreamMessage(_event.Length == 0 ? "message" : _event, string.Join('\n', _data));
        _event = string.Empty;
        _data.Clear();
        return message;
    }
}
