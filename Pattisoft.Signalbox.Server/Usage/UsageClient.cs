using System.Diagnostics.CodeAnalysis;
using System.Net.Http.Json;
using Pattisoft.Signalbox.Server.Http;

namespace Pattisoft.Signalbox.Server.Usage;

/// <summary>Posts one usage report to <c>POST sdk/v1/usage</c> with the server key. Never throws except for cancellation.</summary>
internal sealed class UsageClient(HttpClient http, Uri baseUrl, string serverKey, TimeSpan timeout, TimeProvider time)
{
    private readonly Uri _url = new(EndpointUrls.WithTrailingSlash(baseUrl), "sdk/v1/usage");

    [SuppressMessage("Design", "CA1031", Justification = "A failed report is retried later; it must never reach the host.")]
    public async Task<UsageDelivery> PostAsync(IReadOnlyList<UsageEntry> entries, CancellationToken cancellationToken)
    {
        using var timeoutSource = new CancellationTokenSource(timeout, time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutSource.Token);
        using var request = new HttpRequestMessage(HttpMethod.Post, _url)
        {
            Content = JsonContent.Create(new { flags = entries.Select(entry => new { key = entry.Key, variation = entry.Variation, count = entry.Count }) }),
        };
        request.Headers.Add("X-Server-Key", serverKey);
        try
        {
            using var response = await http.SendAsync(request, linked.Token).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                return UsageDelivery.Sent;
            }

            return (int)response.StatusCode >= 500 ? UsageDelivery.Retry : UsageDelivery.Refused;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return UsageDelivery.Retry;
        }
    }
}
