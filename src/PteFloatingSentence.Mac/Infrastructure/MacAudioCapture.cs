using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.LiveTranscript;

namespace PteFloatingSentence.Mac.Infrastructure;

/// <summary>Captures the sound of other apps and optionally a microphone for Live Transcript and Conversation.</summary>
public sealed class MacAudioCapture : IAudioCapture
{
    private static readonly TimeSpan Stalled = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan SilenceNotice = TimeSpan.FromSeconds(10);

    private readonly object _gate = new();
    private MacMicrophoneStream? _microphone;
    private MacSystemAudioTap? _tap;
    private Timer? _watch;
    private uint _output;
    private long _started;
    private volatile bool _heard;
    private bool _noticed, _failed, _disposed;

    public event Action<TranscriptSource, byte[]>? AudioAvailable;
    public event Action<TranscriptSource, Exception?>? CaptureStopped;

    /// <summary>No sound from other apps so far. macOS sends plain silence when the permission is off.</summary>
    public event Action? NoSystemSound;

    public void Start(LiveTranscriptOptions options)
    {
        try
        {
            lock (_gate)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                if (_microphone != null || _tap != null) return;
                if (options.IncludeSystemAudio)
                {
                    _output = MacAudioDevices.DefaultOutput();
                    _tap = new MacSystemAudioTap(OnSystemAudio);
                    _started = Environment.TickCount64;
                    _watch = new Timer(_ => Watch(), null, 1000, 1000);
                }
                if (options.IncludeMicrophone)
                    _microphone = new MacMicrophoneStream(options.MicrophoneDeviceId,
                        pcm => AudioAvailable?.Invoke(TranscriptSource.Microphone, pcm),
                        () => CaptureStopped?.Invoke(TranscriptSource.Microphone, new IOException("the microphone was disconnected")));
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _watch?.Dispose();
            _microphone?.Dispose();
            _tap?.Dispose();
            _watch = null;
            _microphone = null;
            _tap = null;
        }
    }

    private void OnSystemAudio(byte[] pcm)
    {
        if (!_heard && pcm.AsSpan().IndexOfAnyExcept((byte)0) >= 0) _heard = true;
        AudioAvailable?.Invoke(TranscriptSource.Meeting, pcm);
    }

    /// <summary>Reopens the tap after the output device changes or the Mac wakes, and reports lasting silence once.</summary>
    private void Watch()
    {
        Exception? problem = null;
        if (!Monitor.TryEnter(_gate)) return;
        try
        {
            if (_disposed) return;
            var output = MacAudioDevices.DefaultOutput();
            if (_tap == null || output != _output || _tap.Idle > Stalled)
            {
                _tap?.Dispose();
                _tap = null;
                _output = output;
                try
                {
                    _tap = new MacSystemAudioTap(OnSystemAudio);
                    _failed = false;
                }
                catch (InvalidOperationException ex) when (!_failed)
                {
                    _failed = true;
                    problem = ex;
                }
                catch (InvalidOperationException) { }
            }
        }
        finally { Monitor.Exit(_gate); }
        if (problem != null) CaptureStopped?.Invoke(TranscriptSource.Meeting, problem);
        if (_heard || _noticed || Environment.TickCount64 - _started < SilenceNotice.TotalMilliseconds) return;
        _noticed = true;
        NoSystemSound?.Invoke();
    }
}
