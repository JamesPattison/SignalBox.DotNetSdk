using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Signalbox.Evaluation.Serialization;

namespace Pattisoft.Signalbox.Server.Http;

/// <summary>
/// Downloads the environment's snapshot from <c>GET /sdk/v1/snapshot</c> with the server key. Never throws for a
/// failed request: every failure is a <see cref="SnapshotFetchOutcome.Failed"/> result.
/// </summary>
internal sealed class SnapshotClient(HttpClient http, Uri baseUrl, string serverKey, TimeSpan requestTimeout, TimeProvider time)
{
    internal const string ServerKeyHeader = "X-Server-Key";

    private readonly Uri _snapshotUrl = new(EndpointUrls.WithTrailingSlash(baseUrl), "sdk/v1/snapshot");

    /// <summary>Fetches the snapshot, sending <paramref name="etag"/> as <c>If-None-Match</c> when there is one.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A failed request must never throw into the provider.")]
    public async Task<SnapshotFetchResult> FetchAsync(string? etag, CancellationToken cancellationToken)
    {
        using var timeout = new CancellationTokenSource(requestTimeout, time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        try
        {
            using var request = BuildRequest(etag);
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseContentRead, linked.Token).ConfigureAwait(false);
            return await ReadAsync(response, linked.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return SnapshotFetchResult.Failed;
        }
    }

    private HttpRequestMessage BuildRequest(string? etag)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, _snapshotUrl);
        request.Headers.Add(ServerKeyHeader, serverKey);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (etag is not null && EntityTagHeaderValue.TryParse(etag, out var tag))
        {
            request.Headers.IfNoneMatch.Add(tag);
        }

        return request;
    }

    private static async Task<SnapshotFetchResult> ReadAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        switch (response.StatusCode)
        {
            case HttpStatusCode.NotModified:
                return SnapshotFetchResult.NotModified;
            case HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden:
                return SnapshotFetchResult.Refused;
            case HttpStatusCode.OK:
                var body = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
                return Parse(body, response.Headers.ETag?.ToString());
            default:
                return SnapshotFetchResult.Failed;
        }
    }

    private static SnapshotFetchResult Parse(byte[] body, string? etag)
    {
        try
        {
            return new SnapshotFetchResult(SnapshotFetchOutcome.Updated, FlagSnapshotJson.Deserialize(body), etag);
        }
        catch (JsonException)
        {
            return SnapshotFetchResult.Failed;
        }
    }
}
