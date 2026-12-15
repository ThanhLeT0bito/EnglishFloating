using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.LiveTranscript;

namespace PteFloatingSentence.Windows.Infrastructure;

public interface IRetellRecorder : IDisposable
{
    event Action? Interrupted;
    void Start();

    /// <summary>Returns the current take as 16 kHz mono PCM16, or empty if already stopped.</summary>
    byte[] Stop();
}

public sealed class RetellRecorder : IRetellRecorder
{
    internal delegate IDisposable OpenInput(LiveTranscriptOptions options,
        Action<TranscriptSource, byte[]> audio, Action<TranscriptSource, Exception?> stopped);

    private const int MaxBytes = 40 * 16_000 * sizeof(short);
    private readonly OpenInput _open;
    private readonly Func<string?> _microphoneId;
    private readonly object _gate = new();
    private Take? _current;
    private bool _disposed;

    private sealed class Take
    {
        public readonly byte[] Pcm = new byte[MaxBytes];
        public int Length;
        public bool Interrupted;
        public IDisposable? Input;
    }

    public RetellRecorder() : this(OpenMicrophone,
        () => new TranscriptRecordingStore().LoadOptions().MicrophoneDeviceId) { }

    internal RetellRecorder(OpenInput open, Func<string?> microphoneId)
    {
        _open = open;
        _microphoneId = microphoneId;
    }

    public event Action? Interrupted;

    public void Start()
    {
        Take take;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_current != null) return;
            _current = take = new Take();
        }

        try
        {
            var options = new LiveTranscriptOptions(IncludeMicrophone: true,
                IncludeSystemAudio: false, MicrophoneDeviceId: _microphoneId());
            var input = _open(options, (source, pcm) => Append(take, source, pcm),
                (source, _) => OnStopped(take, source));
            lock (_gate)
            {
                if (_current == take)
                {
                    take.Input = input;
                    return;
                }
            }
            input.Dispose(); // Cancelled while the device was opening.
        }
        catch
        {
            lock (_gate)
            {
                if (_current == take) _current = null;
            }
            throw;
        }
    }

    private void Append(Take take, TranscriptSource source, byte[] pcm)
    {
        lock (_gate)
        {
            if (_current != take || take.Interrupted || source != TranscriptSource.Microphone) return;
            int count = Math.Min(pcm.Length, MaxBytes - take.Length);
            pcm.AsSpan(0, count).CopyTo(take.Pcm.AsSpan(take.Length));
            take.Length += count;
        }
    }

    private void OnStopped(Take take, TranscriptSource source)
    {
        lock (_gate)
        {
            if (_current != take || take.Interrupted || source != TranscriptSource.Microphone) return;
            take.Interrupted = true;
        }
        Interrupted?.Invoke();
    }

    public byte[] Stop()
    {
        var take = Detach(dispose: false);
        return take == null ? [] : take.Pcm[..take.Length];
    }

    public void Dispose() => Detach(dispose: true);

    private Take? Detach(bool dispose)
    {
        Take? take;
        lock (_gate)
        {
            _disposed |= dispose;
            take = _current;
            _current = null;
        }
        // WASAPI can wait for a callback during shutdown. Never hold _gate here.
        take?.Input?.Dispose();
        return take;
    }

    private static IDisposable OpenMicrophone(LiveTranscriptOptions options,
        Action<TranscriptSource, byte[]> audio, Action<TranscriptSource, Exception?> stopped)
    {
        var capture = new AudioCaptureService();
        capture.AudioAvailable += audio;
        capture.CaptureStopped += stopped;
        capture.Start(options); // AudioCaptureService stops partially opened devices on failure.
        return capture;
    }
}
