using System.Net;
using System.Net.Http.Headers;

namespace Pattisoft.Signalbox.Server.Tests.Fakes;

/// <summary>
/// Stands in for the Signalbox API: answers <c>/sdk/v1/snapshot</c> from a queue of replies (repeating the last one
/// when the queue runs dry) and records every request it sees.
/// </summary>
internal sealed class FakeSignalboxHandler : HttpMessageHandler
{
    private readonly Queue<Func<HttpRequestMessage, HttpResponseMessage>> _snapshotReplies = new();
    private readonly List<SeenRequest> _requests = [];
    private readonly Lock _gate = new();
    private Func<HttpRequestMessage, HttpResponseMessage> _lastSnapshotReply = _ => throw new HttpRequestException("No reply queued.");

    /// <summary>Every request received, in order.</summary>
    public IReadOnlyList<SeenRequest> Requests
    {
        get
        {
            lock (_gate)
            {
                return [.. _requests];
            }
        }
    }

    /// <summary>Queues the next reply to a snapshot request.</summary>
    public FakeSignalboxHandler ThenSnapshot(Func<HttpRequestMessage, HttpResponseMessage> reply)
    {
        lock (_gate)
        {
            _snapshotReplies.Enqueue(reply);
        }

        return this;
    }

    /// <summary>Queues a 200 with <paramref name="body"/> and a weak ETag of <paramref name="version"/>.</summary>
    public FakeSignalboxHandler ThenSnapshot(byte[] body, long version) => ThenSnapshot(_ => SnapshotResponse(body, version));

    /// <summary>Queues a network failure: the request throws as if the API were down.</summary>
    public FakeSignalboxHandler ThenNetworkFailure() => ThenSnapshot(_ => throw new HttpRequestException("Connection refused (fake)."));

    /// <summary>Queues a bare status code.</summary>
    public FakeSignalboxHandler ThenStatus(HttpStatusCode status) => ThenSnapshot(_ => new HttpResponseMessage(status));

    /// <summary>A 200 snapshot response, as the API sends it.</summary>
    public static HttpResponseMessage SnapshotResponse(byte[] body, long version)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body) };
        response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        response.Headers.ETag = new EntityTagHeaderValue($"\"{version}\"", isWeak: true);
        return response;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Func<HttpRequestMessage, HttpResponseMessage> reply;
        lock (_gate)
        {
            _requests.Add(SeenRequest.From(request));
            if (_snapshotReplies.TryDequeue(out var next))
            {
                _lastSnapshotReply = next;
            }

            reply = _lastSnapshotReply;
        }

        return Task.FromResult(reply(request));
    }
}
