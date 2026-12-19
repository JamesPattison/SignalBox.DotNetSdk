using System.Net;
using System.Net.Http.Headers;

namespace Pattisoft.Signalbox.Server.Tests.Fakes;

/// <summary>
/// Stands in for the Signalbox API. <c>/sdk/v1/snapshot</c> is answered from a queue of replies (repeating the last
/// one when the queue runs dry); <c>/sdk/v1/stream</c> from a queue of stream replies (an open, silent stream when the
/// queue is empty). Every request is recorded, and every stream body handed out is kept in <see cref="Streams"/>.
/// </summary>
internal sealed class FakeSignalboxHandler : HttpMessageHandler
{
    internal const string SnapshotPath = "/sdk/v1/snapshot";
    internal const string StreamPath = "/sdk/v1/stream";
    internal const string UsagePath = "/sdk/v1/usage";

    private readonly Queue<Func<HttpRequestMessage, Task<HttpResponseMessage>>> _snapshotReplies = new();
    private readonly Queue<Func<HttpResponseMessage>> _streamReplies = new();
    private readonly List<SeenRequest> _requests = [];
    private readonly List<FakeEventStream> _streams = [];
    private readonly Queue<HttpStatusCode> _usageReplies = new();
    private readonly List<UsageReport> _usageReports = [];
    private readonly Lock _gate = new();
    private Func<HttpRequestMessage, Task<HttpResponseMessage>> _lastSnapshotReply = _ => throw new HttpRequestException("No reply queued.");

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

    /// <summary>Every stream body handed out, in order.</summary>
    public IReadOnlyList<FakeEventStream> Streams
    {
        get
        {
            lock (_gate)
            {
                return [.. _streams];
            }
        }
    }

    /// <summary>Every usage report received, in order. Usage reports are kept out of <see cref="Requests"/>.</summary>
    public IReadOnlyList<UsageReport> UsageReports
    {
        get
        {
            lock (_gate)
            {
                return [.. _usageReports];
            }
        }
    }

    /// <summary>Queues the status of the next usage report; 202 when none is queued.</summary>
    public FakeSignalboxHandler ThenUsageStatus(HttpStatusCode status)
    {
        lock (_gate)
        {
            _usageReplies.Enqueue(status);
        }

        return this;
    }

    /// <summary>How many snapshot requests arrived.</summary>
    public int SnapshotRequests => Requests.Count(request => request.Path == SnapshotPath);

    /// <summary>How many stream requests arrived.</summary>
    public int StreamRequests => Requests.Count(request => request.Path == StreamPath);

    /// <summary>Queues the next reply to a snapshot request; it may wait, to hold a poll in flight.</summary>
    public FakeSignalboxHandler ThenSnapshotAsync(Func<HttpRequestMessage, Task<HttpResponseMessage>> reply)
    {
        lock (_gate)
        {
            _snapshotReplies.Enqueue(reply);
        }

        return this;
    }

    /// <summary>Queues the next reply to a snapshot request.</summary>
    public FakeSignalboxHandler ThenSnapshot(Func<HttpRequestMessage, HttpResponseMessage> reply) => ThenSnapshotAsync(request => Task.FromResult(reply(request)));

    /// <summary>Queues a 200 with <paramref name="body"/> and a weak ETag of <paramref name="version"/>.</summary>
    public FakeSignalboxHandler ThenSnapshot(byte[] body, long version) => ThenSnapshot(_ => SnapshotResponse(body, version));

    /// <summary>Queues a network failure: the request throws as if the API were down.</summary>
    public FakeSignalboxHandler ThenNetworkFailure() => ThenSnapshot(_ => throw new HttpRequestException("Connection refused (fake)."));

    /// <summary>Queues a bare status code.</summary>
    public FakeSignalboxHandler ThenStatus(HttpStatusCode status) => ThenSnapshot(_ => new HttpResponseMessage(status));

    /// <summary>Queues an open event stream for the next stream request and returns it.</summary>
    public FakeEventStream ThenStream()
    {
        var stream = new FakeEventStream();
        lock (_gate)
        {
            _streamReplies.Enqueue(() => StreamResponse(stream));
        }

        return stream;
    }

    /// <summary>Queues a bare status code for the next stream request.</summary>
    public FakeSignalboxHandler ThenStreamStatus(HttpStatusCode status)
    {
        lock (_gate)
        {
            _streamReplies.Enqueue(() => new HttpResponseMessage(status));
        }

        return this;
    }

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
        if (request.RequestUri!.AbsolutePath == UsagePath)
        {
            var body = request.Content!.ReadAsStringAsync(cancellationToken).GetAwaiter().GetResult();
            lock (_gate)
            {
                _usageReports.Add(UsageReport.From(request, body));
                return Task.FromResult(new HttpResponseMessage(_usageReplies.TryDequeue(out var status) ? status : HttpStatusCode.Accepted));
            }
        }

        lock (_gate)
        {
            _requests.Add(SeenRequest.From(request));
            if (request.RequestUri!.AbsolutePath == StreamPath)
            {
                var reply = _streamReplies.TryDequeue(out var next) ? next : () => StreamResponse(new FakeEventStream());
                return Task.FromResult(reply());
            }

            if (_snapshotReplies.TryDequeue(out var nextSnapshot))
            {
                _lastSnapshotReply = nextSnapshot;
            }

            return _lastSnapshotReply(request);
        }
    }

    private HttpResponseMessage StreamResponse(FakeEventStream stream)
    {
        _streams.Add(stream);
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(stream) };
        response.Content.Headers.ContentType = new MediaTypeHeaderValue("text/event-stream");
        return response;
    }
}
