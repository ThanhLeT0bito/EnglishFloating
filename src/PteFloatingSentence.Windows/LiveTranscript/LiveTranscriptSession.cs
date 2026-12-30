using System.Diagnostics;
using PteFloatingSentence.Core;

namespace PteFloatingSentence.Windows.LiveTranscript;

/// <summary>
/// One Record → Stop session. Owns capture, engine, builder and periodic flush to the store.
/// Picks Deepgram when a key exists, otherwise Whisper; on a Deepgram fault switches to Whisper.
/// Events are raised on background threads. Owner must await <see cref="StopAsync"/>.
/// </summary>
public sealed class LiveTranscriptSession : IAsyncDisposable
{
    private static readonly TimeSpan FlushInterval = TimeSpan.FromSeconds(10);

    private readonly LiveTranscriptOptions _options;
    private readonly string? _deepgramKey;
    private readonly TranscriptRecordingStore? _store;
    private readonly Func<string?, ITranscriptionEngine> _engineFactory;
    private readonly TranscriptBuilder _builder = new();
    private readonly object _gate = new();
    private readonly Stopwatch _clock = new();
    private readonly IAudioCapture _capture;
    private readonly CancellationTokenSource _cts = new();
    private volatile ITranscriptionEngine? _engine;
    private Task? _switchTask;
    private Task? _flushTask;
    private TranscriptRecording _recording;
    private volatile bool _paused;
    private volatile bool _stopped;
    private int _switching;

    /// <param name="capture">Platform audio input; the session starts, stops and disposes it.</param>
    public LiveTranscriptSession(
        IAudioCapture capture,
        LiveTranscriptOptions options,
        string? deepgramKey,
        TranscriptRecordingStore? store,
        Func<string?, ITranscriptionEngine>? engineFactory = null)
    {
        _capture = capture;
        _options = options.Normalize();
        _deepgramKey = string.IsNullOrWhiteSpace(deepgramKey) ? null : deepgramKey;
        _store = store;
        _engineFactory = engineFactory ?? (key => key is null ? new WhisperEngine() : new DeepgramEngine(key));
        var now = DateTimeOffset.Now;
        _recording = new TranscriptRecording(Guid.NewGuid(), TranscriptRecordingRules.DefaultName(now), now, 0, []);
    }

    /// <summary>Lines changed (final + partial). Snapshot is safe to bind.</summary>
    public event Action<IReadOnlyList<TranscriptLine>>? LinesChanged;
    public event Action<string>? StatusChanged;

    public TranscriptRecording Recording => _recording;
    public string EngineName => _engine?.Name ?? "-";
    public bool IsPaused => _paused;

    private IReadOnlyList<TranscriptSource> Sources =>
        new[] { _options.IncludeSystemAudio ? TranscriptSource.Meeting : (TranscriptSource?)null, _options.IncludeMicrophone ? TranscriptSource.Microphone : null }
            .OfType<TranscriptSource>().DefaultIfEmpty(TranscriptSource.Meeting).ToList();

    private static string LogPath => System.IO.Path.Combine(LiveTranscriptFolder.Local, "live-transcript.log");
    private long _audioBytes;
    private int _results;

    /// <summary>Small diagnostic log (status, errors, counters) so field problems can be traced.</summary>
    internal static void Log(string message)
    {
        try
        {
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(LogPath)!);
            System.IO.File.AppendAllText(LogPath, $"{DateTime.Now:HH:mm:ss.fff} {message}{Environment.NewLine}");
        }
        catch (Exception)
        {
        }
    }

    private static void LogStatus(string status) => Log("Status: " + status);

    public async Task StartAsync()
    {
        Log($"Start: system={_options.IncludeSystemAudio} mic={_options.IncludeMicrophone} deepgram={_deepgramKey is not null}");
        StatusChanged += LogStatus;
        if (!_paused) _clock.Start();
        await StartEngineAsync(_deepgramKey).ConfigureAwait(false);
        _capture.AudioAvailable += OnAudio;
        _capture.CaptureStopped += OnCaptureStopped;
        // Stopped while the engine was still starting (e.g. downloading its model): never open a device.
        if (_stopped) throw new OperationCanceledException();
        _capture.Start(_options);
        if (_stopped)
        {
            _capture.Dispose();
            throw new OperationCanceledException();
        }
        _flushTask = Task.Run(() => FlushLoopAsync(_cts.Token));
    }


    /// <summary>Feeds silence so engines close the current utterance (Deepgram endpointing / Whisper VAD).</summary>
    public void FlushAudio(TimeSpan duration)
    {
        var silence = new byte[(int)(16000 * duration.TotalSeconds) * 2];
        foreach (var source in Sources)
        {
            _engine?.PushAudio(source, silence);
        }
    }

    /// <summary>True while the engine still shows grey (not final) text.</summary>
    public bool HasPartialText
    {
        get
        {
            lock (_gate)
            {
                return _builder.Lines.Any(l => !l.IsFinal);
            }
        }
    }

    /// <summary>Returns all recognised text (final + partial) and clears it for the next utterance.</summary>
    public string TakeText()
    {
        lock (_gate)
        {
            var text = string.Join(' ', _builder.Lines.Select(l => l.Text));
            _builder.Clear();
            return text;
        }
    }
    public void Rename(string name)
    {
        lock (_gate)
        {
            _recording = _recording with { Name = TranscriptRecordingRules.NormalizeName(name, _recording.Name) };
        }
    }

    public void SetPaused(bool paused)
    {
        _paused = paused;
        lock (_gate)
        {
            if (paused) _clock.Stop(); else _clock.Start();
        }
        StatusChanged?.Invoke(paused ? "Paused" : $"Listening ({EngineName})");
    }

    /// <summary>Stops everything and saves the final recording. Idempotent.</summary>
    public async Task<TranscriptRecording> StopAsync()
    {
        if (_stopped)
        {
            return _recording;
        }
        _stopped = true;
        Log($"Stop: audioBytes={Interlocked.Read(ref _audioBytes)} results={_results} paused={_paused}");
        StatusChanged -= LogStatus;
        _capture.AudioAvailable -= OnAudio;
        _capture.CaptureStopped -= OnCaptureStopped;
        _capture.Dispose();
        Log("Stop: capture closed");
        _cts.Cancel();
        if (_flushTask is not null)
        {
            try { await _flushTask.ConfigureAwait(false); } catch (OperationCanceledException) { }
        }
        if (_switchTask is not null)
        {
            try { await _switchTask.ConfigureAwait(false); } catch (Exception) { }
        }
        await DetachEngineAsync().ConfigureAwait(false);
        Flush();
        _cts.Dispose();
        return _recording;
    }

    public async ValueTask DisposeAsync() => await StopAsync().ConfigureAwait(false);

    private async Task StartEngineAsync(string? key)
    {
        var engine = _engineFactory(key);
        engine.ResultReceived += OnResult;
        engine.StatusChanged += OnEngineStatus;
        engine.Faulted += OnEngineFaulted;
        _engine = engine;
        try
        {
            await engine.StartAsync(Sources, _cts.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (key is not null && ex is not OperationCanceledException)
        {
            StatusChanged?.Invoke($"Deepgram unavailable ({ex.Message}) — switching to offline Whisper");
            await DetachEngineAsync().ConfigureAwait(false);
            await StartEngineAsync(null).ConfigureAwait(false);
        }
    }

    private async Task DetachEngineAsync()
    {
        var engine = Interlocked.Exchange(ref _engine, null);
        if (engine is null)
        {
            return;
        }
        engine.StatusChanged -= OnEngineStatus;
        engine.Faulted -= OnEngineFaulted;
        try
        {
            // Stopping still delivers the last words.
            await engine.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Engine teardown errors must not block stopping.
        }
        engine.ResultReceived -= OnResult;
    }

    private void OnAudio(TranscriptSource source, byte[] pcm)
    {
        Interlocked.Add(ref _audioBytes, pcm.Length);
        if (_paused)
        {
            return;
        }
        if (source == TranscriptSource.Microphone && _micMuted)
        {
            // Silence instead of nothing, so the Deepgram stereo channels stay time-aligned.
            pcm = new byte[pcm.Length];
        }
        _engine?.PushAudio(source, pcm);
    }

    private volatile bool _micMuted;

    /// <summary>True when this session opened the microphone (decided at Record time).</summary>
    public bool CapturesMicrophone => _options.IncludeMicrophone;

    /// <summary>Muted mic sends silence (nothing is transcribed). Only matters when the mic is captured.</summary>
    public bool IsMicMuted
    {
        get => _micMuted;
        set => _micMuted = value;
    }

    private void OnCaptureStopped(TranscriptSource source, Exception? error) =>
        StatusChanged?.Invoke($"Audio device stopped ({source}): {error?.Message ?? "unknown"}");

    private void OnEngineStatus(string status) => StatusChanged?.Invoke(status);

    private void OnEngineFaulted(Exception ex)
    {
        Log("Fault: " + ex);
        // D4: Deepgram failed after retries → offline Whisper. Only once at a time.
        if (_stopped || _engine is WhisperEngine || Interlocked.Exchange(ref _switching, 1) == 1)
        {
            StatusChanged?.Invoke($"Error: {ex.Message}");
            return;
        }
        _switchTask = Task.Run(async () =>
        {
            try
            {
                StatusChanged?.Invoke("Deepgram lost — switching to offline Whisper");
                await DetachEngineAsync().ConfigureAwait(false);
                if (!_stopped)
                {
                    await StartEngineAsync(null).ConfigureAwait(false);
                }
            }
            catch (Exception switchError)
            {
                StatusChanged?.Invoke($"Error: {switchError.Message}");
            }
            finally
            {
                Interlocked.Exchange(ref _switching, 0);
            }
        });
    }

    private void OnResult(TranscriptResult result)
    {
        if (Interlocked.Increment(ref _results) <= 3 || (result.IsFinal && _store is null))
        {
            // Conversation sessions (no store) log every final so push-to-talk problems can be traced.
            Log($"Result: {result.Source} final={result.IsFinal} words={result.Words.Count} \"{string.Join(' ', result.Words.Select(w => w.Text))}\"");
        }
        IReadOnlyList<TranscriptLine> snapshot;
        lock (_gate)
        {
            _builder.Apply(result);
            snapshot = _builder.Lines;
        }
        LinesChanged?.Invoke(snapshot);
    }

    private async Task FlushLoopAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(FlushInterval);
        while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
        {
            Flush();
        }
    }

    private void Flush()
    {
        lock (_gate)
        {
            _recording = _recording with
            {
                DurationSeconds = _clock.Elapsed.TotalSeconds,
                Lines = _builder.FinalLines,
            };
        }
        if (_store is null || _recording.Lines.Count == 0)
        {
            return; // nothing worth saving yet
        }
        try
        {
            _store.Save(_recording);
        }
        catch (Exception ex)
        {
            StatusChanged?.Invoke($"Could not save transcript: {ex.Message}");
        }
    }
}
