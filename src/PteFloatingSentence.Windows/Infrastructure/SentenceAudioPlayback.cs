namespace PteFloatingSentence.Windows.Infrastructure;

public sealed record AudioPlaybackState(bool IsLoading, bool IsPlaying, string? Error);

public interface ISentenceAudioPlayback : IDisposable
{
    AudioPlaybackState State { get; }
    event Action<AudioPlaybackState>? StateChanged;
    Task ToggleAsync(string text, string voice, double speed);
    void Stop();

    /// <summary>
    /// Downloads the audio for a text that is about to be played (for example during the practice countdown), so
    /// that <see cref="ToggleAsync"/> can start it at once. Plays nothing, changes no state and never throws.
    /// </summary>
    Task PrefetchAsync(string text, string voice, double speed) => Task.CompletedTask;
}

public sealed class SentenceAudioPlayback : ISentenceAudioPlayback
{
    private readonly IAudioPlayer _player;
    private readonly ITtsService _tts;
    private readonly IAudioCacheManager _cache;
    private readonly object _gate = new();
    private CancellationTokenSource? _request;
    private long _generation;
    private bool _disposed;
    private AudioPlaybackState _state = new(false, false, null);
    private Prefetch? _prefetch;

    /// <summary>
    /// One download ahead of playing. Its task owns <see cref="Cancel"/> and disposes it when it ends; a new
    /// prefetch for another text and Dispose() cancel it. Kept after it finishes so playing the same text reuses
    /// the voice that was picked.
    /// </summary>
    private sealed class Prefetch(string text, string voice, double speed, string resolvedVoice)
    {
        public string Text { get; } = text;
        public double Speed { get; } = speed;
        public string ResolvedVoice { get; } = resolvedVoice;
        public CancellationTokenSource Cancel { get; } = new();
        public Task Task { get; set; } = Task.CompletedTask;
        public bool Finished { get; set; }

        public bool Matches(string otherText, string otherVoice, double otherSpeed) =>
            string.Equals(Text, otherText, StringComparison.Ordinal)
            && string.Equals(voice, otherVoice, StringComparison.Ordinal)
            && Speed.Equals(otherSpeed);
    }

    public SentenceAudioPlayback(IAudioPlayer player, ITtsService tts, IAudioCacheManager cache)
    {
        _player = player ?? throw new ArgumentNullException(nameof(player));
        _tts = tts ?? throw new ArgumentNullException(nameof(tts));
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
    }

    public AudioPlaybackState State
    {
        get { lock (_gate) return _state; }
    }

    public event Action<AudioPlaybackState>? StateChanged;

    public Task PrefetchAsync(string text, string voice, double speed)
    {
        if (string.IsNullOrWhiteSpace(text)) return Task.CompletedTask;

        Prefetch current;
        lock (_gate)
        {
            if (_disposed) return Task.CompletedTask;
            if (_prefetch is { } same && same.Matches(text, voice, speed)) return same.Task;

            CancelPrefetchLocked();
            current = new Prefetch(text, voice, speed, EdgeNeuralTtsService.ResolveVoice(voice));
            _prefetch = current;
        }

        // Open the audio device while the audio downloads.
        (_player as IAudioWarmup)?.Warm();
        current.Task = RunPrefetchAsync(current);
        return current.Task;
    }

    private async Task RunPrefetchAsync(Prefetch prefetch)
    {
        try
        {
            var token = prefetch.Cancel.Token;
            if (_cache.TryGetCachedAudio(prefetch.Text, prefetch.ResolvedVoice, prefetch.Speed, out _)) return;
            using var audio = await _tts.SynthesizeSpeechAsync(prefetch.Text, prefetch.ResolvedVoice, prefetch.Speed, token);
            token.ThrowIfCancellationRequested();
            await _cache.SaveAudioAsync(prefetch.Text, prefetch.ResolvedVoice, prefetch.Speed, audio, token);
        }
        catch
        {
            // Best effort: playing the text downloads it again and reports any error then.
        }
        finally
        {
            // This task owns the source. Mark it finished under the lock first, so nobody cancels a disposed source.
            lock (_gate) prefetch.Finished = true;
            prefetch.Cancel.Dispose();
        }
    }

    private void CancelPrefetchLocked()
    {
        if (_prefetch is { Finished: false } pending)
            pending.Cancel.Cancel();
        _prefetch = null;
    }

    public async Task ToggleAsync(string text, string voice, double speed)
    {
        string resolvedVoice;
        Task? prefetching = null;
        CancellationTokenSource request;
        long generation;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_state.IsLoading || _state.IsPlaying || _player.IsPlaying)
            {
                StopCore();
                return;
            }
            if (string.IsNullOrWhiteSpace(text)) return;
            if (_prefetch is { } prefetch && prefetch.Matches(text, voice, speed))
            {
                // Same text as the prefetch: use its voice (a "random" voice is picked once) and its download.
                resolvedVoice = prefetch.ResolvedVoice;
                if (!prefetch.Finished) prefetching = prefetch.Task;
            }
            else
            {
                resolvedVoice = EdgeNeuralTtsService.ResolveVoice(voice);
            }
            request = new CancellationTokenSource();
            _request = request;
            generation = ++_generation;
            SetState(new AudioPlaybackState(true, false, null));
        }

        try
        {
            // Open the audio device while the audio loads; it is the slow part of starting the first sound.
            (_player as IAudioWarmup)?.Warm();
            if (prefetching is not null)
                await prefetching.WaitAsync(request.Token);

            string path;
            if (!_cache.TryGetCachedAudio(text, resolvedVoice, speed, out path))
            {
                using var audio = await _tts.SynthesizeSpeechAsync(text, resolvedVoice, speed, request.Token);
                request.Token.ThrowIfCancellationRequested();
                await _cache.SaveAudioAsync(text, resolvedVoice, speed, audio, request.Token);
                request.Token.ThrowIfCancellationRequested();
                path = _cache.GetCacheFilePath(text, resolvedVoice, speed);
            }

            lock (_gate)
            {
                if (!IsCurrent(generation)) return;
                // Loading is over. Release the request so Stop() never cancels a source we are about to dispose.
                _request = null;
                SetState(new AudioPlaybackState(false, true, null));
            }

            // Start the player outside the lock so player/UI work never runs while _gate is held.
            await _player.PlayFileAsync(path,
                () => Finish(generation, null),
                error => Finish(generation, $"Playback error: {error.Message}"));

            lock (_gate)
            {
                // Stop() may have run while the player was starting. If nothing newer is playing,
                // silence the orphaned playback.
                if (!IsCurrent(generation) && !_state.IsPlaying && _player.IsPlaying)
                    _player.Stop();
            }
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested)
        {
            Finish(generation, null);
        }
        catch (Exception error)
        {
            Finish(generation, $"Audio error: {error.Message}");
        }
        finally
        {
            // This method owns the request. It is only disposed after it has been detached from
            // _request under the lock, so StopCore() can never Cancel() a disposed source.
            lock (_gate)
            {
                if (ReferenceEquals(_request, request)) _request = null;
            }
            request.Dispose();
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            if (_disposed) return;
            StopCore();
        }
    }

    private void StopCore()
    {
        ++_generation;
        var request = _request;
        _request = null;
        // Cancel only: the in-flight ToggleAsync owns the source and disposes it in its finally block.
        request?.Cancel();
        if (_player.IsPlaying) _player.Stop();
        SetState(new AudioPlaybackState(false, false, null));
    }

    // Every Stop/Finish/new request bumps _generation, so the generation alone identifies the live request.
    private bool IsCurrent(long generation) => !_disposed && generation == _generation;

    private void Finish(long generation, string? error)
    {
        lock (_gate)
        {
            if (!IsCurrent(generation)) return;
            ++_generation;
            _request = null;
            if (_player.IsPlaying) _player.Stop();
            SetState(new AudioPlaybackState(false, false, error));
        }
    }

    private void SetState(AudioPlaybackState state)
    {
        if (_state == state) return;
        _state = state;
        StateChanged?.Invoke(state);
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            StopCore();
            CancelPrefetchLocked();
            _disposed = true;
            StateChanged = null;
            _player.Dispose();
        }
    }
}
