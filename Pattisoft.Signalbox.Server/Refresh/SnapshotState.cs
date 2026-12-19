using Signalbox.Evaluation.Model;

namespace Pattisoft.Signalbox.Server.Refresh;

/// <summary>The snapshot being served and the ETag it came with, swapped together as one reference.</summary>
internal sealed record SnapshotState(FlagSnapshot Snapshot, string? ETag);
