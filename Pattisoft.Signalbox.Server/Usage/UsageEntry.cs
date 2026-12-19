namespace Pattisoft.Signalbox.Server.Usage;

/// <summary>How often one flag served one variation (<c>null</c>: the caller's default) since the last report.</summary>
internal sealed record UsageEntry(string Key, int? Variation, long Count);
