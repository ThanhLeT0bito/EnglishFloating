using NAudio.Wave;

namespace PteFloatingSentence.Windows.Infrastructure;

/// <summary>A player that can open its audio device ahead of the first sound.</summary>
public interface IAudioWarmup
{
    /// <summary>Starts opening the audio device in the background. Safe to call often; never throws.</summary>
    void Warm();
}

/// <summary>
/// Plays cached MP3 files through one audio device that stays open between sounds.
/// <para>
/// Opening the Windows audio device is the slow part of starting a sound (measured 2026-11-11 on the user's PC:
/// about 0.4 s, 1 s the first time; WPF's MediaPlayer paid about 0.85 s on every play). This player opens the
/// device once, on a background thread, and afterwards only swaps the file it reads from, so a sound starts within
/// the device's buffer time.
/// </para>
/// <para>
/// Lifetime: the player owns the device and the open file. <see cref="Dispose"/> removes the device's
/// PlaybackStopped handler, closes the device and the file, and a device still being opened is closed as soon as
/// the open finishes. Callbacks run on the thread (SynchronizationContext) that called <see cref="PlayFileAsync"/>.
/// </para>
/// </summary>
public sealed class NAudioPlayer : IAudioPlayer, IAudioWarmup
{
    /// <summary>The format of the app's cached speech (Edge TTS "audio-24khz-48kbitrate-mono-mp3" decoded).</summary>
    public static readonly WaveFormat SpeechFormat = new(24000, 16, 1);

    private readonly Func<IWavePlayer> _createDevice;
    private readonly Func<string, WaveStream> _openFile;
    private readonly object _gate = new();

    private Output? _output;
    private Task<Output>? _opening;
    private Output? _openingOutput;
    private Action? _onEnded;
    private Action<Exception>? _onError;
    private SynchronizationContext? _callbackContext;
    private long _generation;
    private bool _stopping;
    private bool _isPlaying;
    private bool _disposed;

    // Keep the temporary recording unlocked while the device opens asynchronously.
    internal static NAudioPlayer ForShadowing() =>
        new(() => new WaveOutEvent { DesiredLatency = 100 },
            path => new WaveFileReader(new System.IO.MemoryStream(System.IO.File.ReadAllBytes(path), writable: false)));

    internal static NAudioPlayer ForRecording() =>
        new(() => new WaveOutEvent { DesiredLatency = 100 }, path => new WaveFileReader(path));

    public NAudioPlayer()
        : this(() => new WaveOutEvent { DesiredLatency = 100 }, path => new Mp3FileReaderBase(path, format => new AcmMp3FrameDecompressor(format)))
    {
    }

    internal NAudioPlayer(Func<IWavePlayer> createDevice, Func<string, WaveStream> openFile)
    {
        _createDevice = createDevice ?? throw new ArgumentNullException(nameof(createDevice));
        _openFile = openFile ?? throw new ArgumentNullException(nameof(openFile));
    }

    public bool IsPlaying
    {
        get { lock (_gate) return _isPlaying; }
    }

    public void Warm()
    {
        try
        {
            Task<Output> opening;
            lock (_gate)
            {
                if (_disposed) return;
                opening = OpenLocked(SpeechFormat);
            }

            // Observe a failed open so it is never an unobserved task exception; the next play reports it.
            _ = opening.ContinueWith(static task => _ = task.Exception, TaskContinuationOptions.OnlyOnFaulted);
        }
        catch
        {
            // Warming is an optimization only.
        }
    }

    public async Task PlayFileAsync(string filePath, Action onEnded, Action<Exception> onError)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(onEnded);
        ArgumentNullException.ThrowIfNull(onError);

        long generation;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            StopLocked();
            generation = ++_generation;
            _onEnded = onEnded;
            _onError = onError;
            _callbackContext = SynchronizationContext.Current;
            _isPlaying = true;
        }

        WaveStream? reader = null;
        var deviceInUse = false;
        try
        {
            reader = _openFile(filePath);
            deviceInUse = true;
            Task<Output> opening;
            lock (_gate)
            {
                if (_disposed || generation != _generation) return;
                opening = OpenLocked(reader.WaveFormat);
            }

            var output = await opening.ConfigureAwait(true);

            lock (_gate)
            {
                // Stop(), Dispose() or a newer play ran while the device was opening.
                if (_disposed || generation != _generation || !ReferenceEquals(output, _output)) return;
                output.Source.Set(reader);
                reader = null;
                // After Stop() the device finishes stopping first; its PlaybackStopped handler starts this file.
                if (!_stopping)
                    output.Device.Play();
            }
        }
        catch (Exception error)
        {
            Action<Exception>? failed;
            SynchronizationContext? context;
            lock (_gate)
            {
                if (_disposed || generation != _generation) return;
                (failed, context) = (_onError, _callbackContext);
                // A file that cannot be read says nothing about the device; a device error means reopen next time.
                if (deviceInUse)
                    DropOutputLocked();
                ResetLocked();
            }

            Invoke(context, () => failed?.Invoke(error));
        }
        finally
        {
            reader?.Dispose();
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            if (_disposed) return;
            ++_generation;
            StopLocked();
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            ++_generation;
            ResetLocked();
            DropOutputLocked();
            // A device still opening is released by OpenAsync when the open finishes.
        }
    }

    /// <summary>The ready device for <paramref name="format"/>, or the task that is opening one.</summary>
    private Task<Output> OpenLocked(WaveFormat format)
    {
        if (_output is { } ready && ready.Format.Equals(format))
            return Task.FromResult(ready);
        if (_opening is { } pending && _openingOutput is { } candidate && candidate.Format.Equals(format))
            return pending;

        // Created on the caller's thread: WaveOutEvent raises PlaybackStopped on the SynchronizationContext it was
        // created on. Only the slow Init runs on the thread pool.
        var output = new Output(_createDevice(), new SwitchableSource(format), format);
        output.Device.PlaybackStopped += Device_PlaybackStopped;
        _openingOutput = output;
        // OpenAsync touches the fields only after its first await, under _gate, which this caller still holds.
        return _opening = OpenAsync(output);
    }

    private async Task<Output> OpenAsync(Output output)
    {
        try
        {
            await Task.Run(() => output.Device.Init(output.Source)).ConfigureAwait(false);
        }
        catch
        {
            lock (_gate)
            {
                ForgetOpeningLocked(output);
                Release(output);
            }

            throw;
        }

        lock (_gate)
        {
            ForgetOpeningLocked(output);
            if (_disposed)
            {
                Release(output);
                throw new ObjectDisposedException(nameof(NAudioPlayer));
            }

            var previous = _output;
            _output = output;
            if (previous is not null)
                Release(previous);
            return output;
        }
    }

    private void ForgetOpeningLocked(Output output)
    {
        if (!ReferenceEquals(_openingOutput, output))
            return;
        _opening = null;
        _openingOutput = null;
    }

    private void Device_PlaybackStopped(object? sender, StoppedEventArgs e)
    {
        Action? ended = null;
        Action<Exception>? failed = null;
        var failure = e.Exception;
        SynchronizationContext? context;
        lock (_gate)
        {
            if (_disposed || _output is not { } output || !ReferenceEquals(sender, output.Device))
                return;

            _stopping = false;
            context = _callbackContext;
            if (failure is null && output.Source.HasPending)
            {
                // A file was queued while the device was stopping (or this event is from the sound before it).
                try
                {
                    output.Device.Play();
                    return;
                }
                catch (Exception error)
                {
                    failure = error;
                }
            }

            if (failure is not null)
            {
                // The device is broken (unplugged, driver error): drop it so the next play opens a fresh one.
                failed = _onError;
                DropOutputLocked();
                ResetLocked();
            }
            else if (output.Source.Ended)
            {
                ended = _onEnded;
                output.Source.Clear();
                ResetLocked();
            }
        }

        // Callbacks run outside the lock: they re-enter the player (Stop, the next play).
        if (failed is not null && failure is not null)
            Invoke(context, () => failed(failure));
        else if (ended is not null)
            Invoke(context, ended);
    }

    /// <summary>Silences the current sound and forgets its callbacks. The device stays open.</summary>
    private void StopLocked()
    {
        ResetLocked();
        if (_output is not { } output)
            return;

        output.Source.Clear();
        try
        {
            if (output.Device.PlaybackState != PlaybackState.Stopped)
            {
                // Set before Stop(): a device may raise PlaybackStopped from inside Stop().
                _stopping = true;
                output.Device.Stop();
            }
        }
        catch
        {
            DropOutputLocked();
        }
    }

    private void ResetLocked()
    {
        _onEnded = null;
        _onError = null;
        _isPlaying = false;
    }

    private void DropOutputLocked()
    {
        _stopping = false;
        if (_output is not { } output)
            return;
        _output = null;
        Release(output);
    }

    private void Release(Output output)
    {
        output.Device.PlaybackStopped -= Device_PlaybackStopped;
        try
        {
            output.Device.Dispose();
        }
        catch
        {
            // Best effort: the device may already be gone.
        }

        output.Source.Clear();
    }

    private static void Invoke(SynchronizationContext? context, Action action)
    {
        if (context is null || ReferenceEquals(context, SynchronizationContext.Current))
            action();
        else
            context.Post(static state => ((Action)state!)(), action);
    }

    private sealed record Output(IWavePlayer Device, SwitchableSource Source, WaveFormat Format);

    /// <summary>The device's endless input: the current file, or silence (end of data) when there is none.</summary>
    private sealed class SwitchableSource(WaveFormat format) : IWaveProvider
    {
        private readonly object _lock = new();
        private WaveStream? _stream;
        private bool _ended;

        public WaveFormat WaveFormat => format;

        /// <summary>A file is set and has not been read to its end.</summary>
        public bool HasPending
        {
            get { lock (_lock) return _stream is not null && !_ended; }
        }

        /// <summary>The current file was read to its end.</summary>
        public bool Ended
        {
            get { lock (_lock) return _stream is not null && _ended; }
        }

        public void Set(WaveStream stream)
        {
            lock (_lock)
            {
                _stream?.Dispose();
                _stream = stream;
                _ended = false;
            }
        }

        public void Clear()
        {
            lock (_lock)
            {
                _stream?.Dispose();
                _stream = null;
                _ended = false;
            }
        }

        public int Read(byte[] buffer, int offset, int count)
        {
            lock (_lock)
            {
                if (_stream is null)
                    return 0;
                var read = _stream.Read(buffer, offset, count);
                if (read == 0)
                    _ended = true;
                return read;
            }
        }
    }
}
