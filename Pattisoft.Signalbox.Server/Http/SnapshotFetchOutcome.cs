namespace Pattisoft.Signalbox.Server.Http;

/// <summary>How a snapshot request ended.</summary>
internal enum SnapshotFetchOutcome
{
    /// <summary>A new snapshot arrived.</summary>
    Updated,

    /// <summary><c>304</c>: the snapshot held is current.</summary>
    NotModified,

    /// <summary><c>401</c> or <c>403</c>: the key is unknown, revoked or not a server key.</summary>
    Refused,

    /// <summary>No usable answer: network error, timeout, server error or a body that isn't a snapshot.</summary>
    Failed,
}
