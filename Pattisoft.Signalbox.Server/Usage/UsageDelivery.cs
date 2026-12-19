namespace Pattisoft.Signalbox.Server.Usage;

/// <summary>How one usage report went.</summary>
internal enum UsageDelivery
{
    /// <summary>The API took it.</summary>
    Sent,

    /// <summary>A network error, timeout or 5xx: keep the counts for next time.</summary>
    Retry,

    /// <summary>A 4xx: the API will never take these counts, so drop them.</summary>
    Refused,
}
