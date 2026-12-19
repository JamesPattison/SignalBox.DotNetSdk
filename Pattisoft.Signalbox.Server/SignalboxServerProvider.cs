using System.Diagnostics.CodeAnalysis;
using OpenFeature;
using OpenFeature.Constant;
using OpenFeature.Error;
using OpenFeature.Model;
using Pattisoft.Signalbox.Server.Evaluation;
using Pattisoft.Signalbox.Server.Http;
using Pattisoft.Signalbox.Server.Refresh;
using Pattisoft.Signalbox.Server.Usage;
using Signalbox.Evaluation;
using Signalbox.Evaluation.Model;

namespace Pattisoft.Signalbox.Server;

/// <summary>
/// The OpenFeature server provider for Signalbox. It downloads the environment's snapshot with a server key and
/// evaluates every flag locally, so a lookup never waits on the network. If the first download fails, every flag
/// serves the caller's default with <c>PROVIDER_NOT_READY</c> and the download is retried each poll interval.
/// It polls with ETags and, when streaming, polls at once on a change notice. A new snapshot emits
/// <c>PROVIDER_CONFIGURATION_CHANGED</c>; a failed poll keeps serving the last snapshot and emits
/// <c>PROVIDER_STALE</c> once, then <c>PROVIDER_READY</c> on recovery.
/// </summary>
public sealed class SignalboxServerProvider : FeatureProvider, IAsyncDisposable
{
    private const string ProviderName = "Signalbox";

    private readonly Evaluator _evaluator = new();
    private readonly SignalboxServerOptions _options;
    private readonly SnapshotClient _snapshots;
    private readonly HttpClient _http;
    private readonly bool _ownsHttp;
    private readonly TimeProvider _time;
    private CancellationTokenSource _stopping = new();
    private bool _disposed;
    private readonly Poller _poller;
    private readonly ChangeListener? _listener;
    private readonly UsageCounter? _usageCounter;
    private readonly UsageReporter? _usage;
    private readonly List<Task> _background = [];
    private volatile SnapshotState? _current;
    private bool _stale;

    /// <summary>Creates the provider. Throws <see cref="ArgumentException"/> for unusable options; nothing is fetched yet.</summary>
    public SignalboxServerProvider(SignalboxServerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        _options = options;
        _ownsHttp = options.HttpClient is null;
        _http = options.HttpClient ?? new HttpClient();
        _time = options.TimeProvider ?? TimeProvider.System;
        _snapshots = new SnapshotClient(_http, options.BaseUrl, options.ServerKey, options.RequestTimeout, _time);
        _poller = new Poller(options.PollInterval, _time, PollAsync);
        if (options.SendUsage)
        {
            _usageCounter = new UsageCounter();
            _usage = new UsageReporter(
                _usageCounter, new UsageClient(_http, options.BaseUrl, options.ServerKey, options.RequestTimeout, _time), options.UsageInterval, _time);
        }

        _listener = options.Streaming
            ? new ChangeListener(_http, options.BaseUrl, options.ServerKey, _time, () => _current?.Snapshot.Version, _poller.RequestPoll)
            : null;
    }

    /// <inheritdoc />
    public override Metadata GetMetadata() => new(ProviderName);

    /// <summary>
    /// Downloads the first snapshot and starts refreshing. When the download fails this throws, so OpenFeature marks
    /// the provider Error; the provider keeps retrying and reports Ready on the first success.
    /// </summary>
    public override async Task InitializeAsync(EvaluationContext context, CancellationToken cancellationToken = default)
    {
        var first = await _snapshots.FetchAsync(etag: null, cancellationToken).ConfigureAwait(false);
        Apply(first, announce: false);
        StartBackground();
        if (_current is null)
        {
            throw new ProviderNotReadyException("Signalbox: the first snapshot download failed; retrying every poll interval.");
        }
    }

    /// <inheritdoc />
    public override async Task ShutdownAsync(CancellationToken cancellationToken = default) => await StopAsync().ConfigureAwait(false);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        lock (_background)
        {
            _disposed = true;
        }

        await StopAsync().ConfigureAwait(false);
        _stopping.Dispose();
        if (_ownsHttp)
        {
            _http.Dispose();
        }
    }

    /// <inheritdoc />
    public override Task<ResolutionDetails<bool>> ResolveBooleanValueAsync(string flagKey, bool defaultValue, EvaluationContext? context = null, CancellationToken cancellationToken = default) =>
        Task.FromResult(Resolve(flagKey, defaultValue, context, JsonValueReaders.Boolean));

    /// <inheritdoc />
    public override Task<ResolutionDetails<string>> ResolveStringValueAsync(string flagKey, string defaultValue, EvaluationContext? context = null, CancellationToken cancellationToken = default) =>
        Task.FromResult(Resolve(flagKey, defaultValue, context, JsonValueReaders.String));

    /// <inheritdoc />
    public override Task<ResolutionDetails<int>> ResolveIntegerValueAsync(string flagKey, int defaultValue, EvaluationContext? context = null, CancellationToken cancellationToken = default) =>
        Task.FromResult(Resolve(flagKey, defaultValue, context, JsonValueReaders.Integer));

    /// <inheritdoc />
    public override Task<ResolutionDetails<double>> ResolveDoubleValueAsync(string flagKey, double defaultValue, EvaluationContext? context = null, CancellationToken cancellationToken = default) =>
        Task.FromResult(Resolve(flagKey, defaultValue, context, JsonValueReaders.Double));

    /// <inheritdoc />
    public override Task<ResolutionDetails<Value>> ResolveStructureValueAsync(string flagKey, Value defaultValue, EvaluationContext? context = null, CancellationToken cancellationToken = default) =>
        Task.FromResult(Resolve(flagKey, defaultValue, context, JsonValueReaders.Structure));

    [SuppressMessage("Design", "CA1031", Justification = "An evaluation must never throw into the caller.")]
    private ResolutionDetails<T> Resolve<T>(string flagKey, T defaultValue, EvaluationContext? context, JsonValueReader<T> read)
    {
        try
        {
            if (_current is not { } current)
            {
                return ResultMapper.Error(flagKey, defaultValue, ErrorType.ProviderNotReady);
            }

            if (ContextMapper.ToEvalContext(context) is not { } evalContext)
            {
                return ResultMapper.Error(flagKey, defaultValue, ErrorType.TargetingKeyMissing);
            }

            var result = _evaluator.Evaluate(current.Snapshot, flagKey, evalContext);
            var details = ResultMapper.ToDetails(result, defaultValue, read);
            if (_usageCounter is not null && current.Snapshot.Flags.ContainsKey(flagKey))
            {
                _usageCounter.Count(flagKey, details.ErrorType == ErrorType.None ? result.VariationIndex : null);
            }

            return details;
        }
        catch (Exception)
        {
            return ResultMapper.Error(flagKey, defaultValue, ErrorType.General);
        }
    }

    /// <summary>
    /// Starts polling and streaming, once. After <see cref="ShutdownAsync"/> (OpenFeature shuts a provider down when
    /// another replaces it) a new <see cref="InitializeAsync"/> starts them again; after disposal, never.
    /// </summary>
    private void StartBackground()
    {
        lock (_background)
        {
            if (_disposed)
            {
                return;
            }

            if (_stopping.IsCancellationRequested)
            {
                _stopping.Dispose();
                _stopping = new CancellationTokenSource();
                _background.Clear();
                _stale = false;
            }

            if (_background.Count > 0)
            {
                return;
            }

            var stopping = _stopping.Token;
            _background.Add(Task.Run(() => _poller.RunAsync(stopping), CancellationToken.None));
            if (_listener is not null)
            {
                _background.Add(Task.Run(() => _listener.RunAsync(stopping), CancellationToken.None));
            }

            if (_usage is not null)
            {
                _background.Add(Task.Run(() => _usage.RunAsync(stopping), CancellationToken.None));
            }
        }
    }

    private async Task PollAsync(CancellationToken stopping) =>
        Apply(await _snapshots.FetchAsync(_current?.ETag, stopping).ConfigureAwait(false), announce: true);

    /// <summary>Applies one fetch result. Called by start-up, then only by the poller, so never concurrently.</summary>
    private void Apply(SnapshotFetchResult result, bool announce)
    {
        var previous = _current;
        switch (result)
        {
            case { Outcome: SnapshotFetchOutcome.Updated, Snapshot: { } snapshot }:
                _current = new SnapshotState(snapshot, result.ETag);
                if (announce)
                {
                    AnnounceUpdate(previous, snapshot);
                }

                break;
            case { Outcome: SnapshotFetchOutcome.NotModified }:
                Recover(announce);
                break;
            default:
                if (announce && previous is not null && !_stale)
                {
                    _stale = true;
                    Emit(ProviderEventTypes.ProviderStale);
                }

                break;
        }
    }

    private void AnnounceUpdate(SnapshotState? previous, FlagSnapshot snapshot)
    {
        if (previous is null)
        {
            Emit(ProviderEventTypes.ProviderReady);
            return;
        }

        Recover(announce: true);
        if (previous.Snapshot.Version != snapshot.Version)
        {
            Emit(ProviderEventTypes.ProviderConfigurationChanged, ChangedFlags.Between(previous.Snapshot, snapshot));
        }
    }

    private void Recover(bool announce)
    {
        if (announce && _stale)
        {
            _stale = false;
            Emit(ProviderEventTypes.ProviderReady);
        }
    }

    private void Emit(ProviderEventTypes type, List<string>? flagsChanged = null) =>
        EventChannel.Writer.TryWrite(new ProviderEventPayload { Type = type, ProviderName = ProviderName, FlagsChanged = flagsChanged });

    private async Task StopAsync()
    {
        CancellationTokenSource stopping;
        Task[] background;
        lock (_background)
        {
            stopping = _stopping;
            background = [.. _background];
        }

        if (!stopping.IsCancellationRequested)
        {
            await stopping.CancelAsync().ConfigureAwait(false);
        }

        await Task.WhenAll(background).ConfigureAwait(false);
        if (_usage is not null)
        {
            await _usage.FlushAsync(CancellationToken.None).ConfigureAwait(false);
        }
    }
}
