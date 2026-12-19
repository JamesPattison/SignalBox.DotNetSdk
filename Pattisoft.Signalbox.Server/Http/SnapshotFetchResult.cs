using Signalbox.Evaluation.Model;

namespace Pattisoft.Signalbox.Server.Http;

/// <summary>One snapshot request's result; <see cref="Snapshot"/> and <see cref="ETag"/> are set when it was updated.</summary>
internal sealed record SnapshotFetchResult(SnapshotFetchOutcome Outcome, FlagSnapshot? Snapshot = null, string? ETag = null)
{
    public static SnapshotFetchResult NotModified { get; } = new(SnapshotFetchOutcome.NotModified);

    public static SnapshotFetchResult Refused { get; } = new(SnapshotFetchOutcome.Refused);

    public static SnapshotFetchResult Failed { get; } = new(SnapshotFetchOutcome.Failed);
}
