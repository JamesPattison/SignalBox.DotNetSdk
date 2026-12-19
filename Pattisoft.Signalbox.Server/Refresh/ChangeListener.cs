using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Pattisoft.Signalbox.Server.Http;

namespace Pattisoft.Signalbox.Server.Refresh;

/// <summary>
/// Listens to <c>GET /sdk/v1/stream</c> for change notices and asks for a poll when one arrives (the stream carries
/// versions, never flags). Reconnects after 1 s, doubling to 30 s; stops for good on 401 or 403; treats 45 s without
/// any data as a dead connection (the API sends a heartbeat every 15 s). Its trouble never changes provider status.
/// </summary>
internal sealed class ChangeListener(HttpClient http, Uri baseUrl, string serverKey, TimeProvider time, Func<long?> currentVersion, Action requestPoll)
{
    private static readonly TimeSpan Silence = TimeSpan.FromSeconds(45);

    private readonly Uri _streamUrl = new(EndpointUrls.WithTrailingSlash(baseUrl), "sdk/v1/stream");
    private readonly Backoff _backoff = new();

    /// <summary>Listens until <paramref name="stopping"/> is cancelled or the key is refused.</summary>
    public async Task RunAsync(CancellationToken stopping)
    {
        while (!stopping.IsCancellationRequested)
        {
            if (await ListenOnceAsync(stopping).ConfigureAwait(false))
            {
                return;
            }

            try
            {
                await Task.Delay(_backoff.Next(), time, stopping).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    [SuppressMessage("Design", "CA1031", Justification = "A broken stream is retried; it must never crash the host.")]
    /// <summary>One connection, until it ends; true when the key was refused and listening should stop for good.</summary>
    private async Task<bool> ListenOnceAsync(CancellationToken stopping)
    {
        using var silence = new CancellationTokenSource(Silence, time);
        using var connection = CancellationTokenSource.CreateLinkedTokenSource(stopping, silence.Token);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, _streamUrl);
            request.Headers.Add(SnapshotClient.ServerKeyHeader, serverKey);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, connection.Token).ConfigureAwait(false);
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                return true;
            }

            if (response.IsSuccessStatusCode)
            {
                await ReadAsync(response, silence, connection.Token).ConfigureAwait(false);
            }
        }
        catch (Exception)
        {
            // Ended, timed out by the watchdog, or failed: reconnect after the back-off (or stop, if stopping).
        }

        return false;
    }

    private async Task ReadAsync(HttpResponseMessage response, CancellationTokenSource silence, CancellationToken connection)
    {
        await using var body = await response.Content.ReadAsStreamAsync(connection).ConfigureAwait(false);
        using var reader = new StreamReader(body, Encoding.UTF8);
        var parser = new EventStreamParser();
        var buffer = new char[4096];
        int read;
        while ((read = await reader.ReadAsync(buffer.AsMemory(), connection).ConfigureAwait(false)) > 0)
        {
            silence.CancelAfter(Silence);
            foreach (var message in parser.Push(new string(buffer, 0, read)))
            {
                Handle(message);
            }
        }
    }

    private void Handle(StreamMessage message)
    {
        switch (message.Event)
        {
            case "ready":
                _backoff.Reset();
                if (VersionOf(message.Data) != currentVersion())
                {
                    requestPoll();
                }

                break;
            case "changed":
                requestPoll();
                break;
        }
    }

    [SuppressMessage("Design", "CA1031", Justification = "Malformed data from a proxy is ignored.")]
    private static long? VersionOf(string data)
    {
        try
        {
            using var document = JsonDocument.Parse(data);
            return document.RootElement.TryGetProperty("version", out var version) && version.TryGetInt64(out var value) ? value : null;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
