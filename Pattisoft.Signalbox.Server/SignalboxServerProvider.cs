using System.Diagnostics.CodeAnalysis;
using OpenFeature;
using OpenFeature.Constant;
using OpenFeature.Error;
using OpenFeature.Model;
using Pattisoft.Signalbox.Server.Evaluation;
using Pattisoft.Signalbox.Server.Http;
using Pattisoft.Signalbox.Server.Refresh;
using Signalbox.Evaluation;

namespace Pattisoft.Signalbox.Server;

/// <summary>
/// The OpenFeature server provider for Signalbox. It downloads the environment's snapshot with a server key and
/// evaluates every flag locally, so a lookup never waits on the network. If the first download fails, every flag
/// serves the caller's default with <c>PROVIDER_NOT_READY</c> and the download is retried each poll interval.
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
    private readonly CancellationTokenSource _stopping = new();
    private volatile SnapshotState? _current;
    private Task? _refresh;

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
        _refresh ??= Task.Run(() => RefreshLoopAsync(_stopping.Token), CancellationToken.None);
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

            return ResultMapper.ToDetails(_evaluator.Evaluate(current.Snapshot, flagKey, evalContext), defaultValue, read);
        }
        catch (Exception)
        {
            return ResultMapper.Error(flagKey, defaultValue, ErrorType.General);
        }
    }

    [SuppressMessage("Design", "CA1031", Justification = "Background refresh must never crash the host.")]
    private async Task RefreshLoopAsync(CancellationToken stopping)
    {
        while (!stopping.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(_options.PollInterval, _time, stopping).ConfigureAwait(false);
                Apply(await _snapshots.FetchAsync(_current?.ETag, stopping).ConfigureAwait(false), announce: true);
            }
            catch (OperationCanceledException) when (stopping.IsCancellationRequested)
            {
                return;
            }
            catch (Exception)
            {
                // Keep serving the last snapshot and try again next interval.
            }
        }
    }

    private void Apply(SnapshotFetchResult result, bool announce)
    {
        if (result is not { Outcome: SnapshotFetchOutcome.Updated, Snapshot: { } snapshot })
        {
            return;
        }

        var wasReady = _current is not null;
        _current = new SnapshotState(snapshot, result.ETag);
        if (announce && !wasReady)
        {
            Emit(ProviderEventTypes.ProviderReady);
        }
    }

    private void Emit(ProviderEventTypes type) =>
        EventChannel.Writer.TryWrite(new ProviderEventPayload { Type = type, ProviderName = ProviderName });

    private async Task StopAsync()
    {
        if (!_stopping.IsCancellationRequested)
        {
            await _stopping.CancelAsync().ConfigureAwait(false);
        }

        if (_refresh is { } refresh)
        {
            await refresh.ConfigureAwait(false);
        }
    }
}
