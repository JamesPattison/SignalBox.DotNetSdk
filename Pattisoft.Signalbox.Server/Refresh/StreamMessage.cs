namespace Pattisoft.Signalbox.Server.Refresh;

/// <summary>One Server-Sent Events message: its <c>event:</c> name (<c>message</c> when absent) and its joined <c>data:</c> lines.</summary>
internal sealed record StreamMessage(string Event, string Data);
