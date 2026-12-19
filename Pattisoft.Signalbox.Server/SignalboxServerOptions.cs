namespace Pattisoft.Signalbox.Server;

/// <summary>How <see cref="SignalboxServerProvider"/> reaches the Signalbox API and keeps its flags fresh.</summary>
public sealed class SignalboxServerOptions
{
    /// <summary>The API's base URL, such as <c>http://localhost:5080/</c>. Required.</summary>
    public required Uri BaseUrl { get; init; }

    /// <summary>The environment's server key (<c>sbs_…</c>). Required. A secret: keep it out of source control and browsers.</summary>
    public required string ServerKey { get; init; }

    /// <summary>How often the snapshot is re-checked. At least one second; 30 seconds by default.</summary>
    public TimeSpan PollInterval { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Whether to listen for change notices so changes arrive within a second. On by default.</summary>
    public bool Streaming { get; init; } = true;

    /// <summary>How long one snapshot request may take. 10 seconds by default.</summary>
    public TimeSpan RequestTimeout { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Whether to report how often each flag is read, so the admin can show flags nobody reads any more. Counts only,
    /// never context. On by default.
    /// </summary>
    public bool SendUsage { get; init; } = true;

    /// <summary>How often usage is reported. At least one second; 60 seconds by default.</summary>
    public TimeSpan UsageInterval { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>The HTTP client to use. The provider makes and owns one when this is null.</summary>
    public HttpClient? HttpClient { get; init; }

    /// <summary>The clock, for tests. The system clock when null.</summary>
    public TimeProvider? TimeProvider { get; init; }

    /// <summary>Throws for an unusable option. Messages name the option and never echo the server key.</summary>
    internal void Validate()
    {
        if (BaseUrl is not { IsAbsoluteUri: true } || (BaseUrl.Scheme != Uri.UriSchemeHttp && BaseUrl.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException("BaseUrl must be an absolute http or https URL.", nameof(BaseUrl));
        }

        if (string.IsNullOrWhiteSpace(ServerKey) || ServerKey.Any(character => char.IsWhiteSpace(character) || char.IsControl(character)))
        {
            throw new ArgumentException("ServerKey is required and must not contain spaces or control characters.", nameof(ServerKey));
        }

        if (PollInterval < TimeSpan.FromSeconds(1))
        {
            throw new ArgumentOutOfRangeException(nameof(PollInterval), PollInterval, "PollInterval must be at least one second.");
        }

        if (UsageInterval < TimeSpan.FromSeconds(1))
        {
            throw new ArgumentOutOfRangeException(nameof(UsageInterval), UsageInterval, "UsageInterval must be at least one second.");
        }

        if (RequestTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(RequestTimeout), RequestTimeout, "RequestTimeout must be positive.");
        }
    }
}
