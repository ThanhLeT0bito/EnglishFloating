using NAudio.CoreAudioApi;
using NAudio.Wave;
using PteFloatingSentence.Core;

namespace PteFloatingSentence.Windows.LiveTranscript;

/// <summary>
/// Captures Windows system audio (loopback of a render device — works with headphones too)
/// and optionally a microphone, and emits 16 kHz mono PCM16 per source.
/// Owner calls <see cref="Stop"/>/<see cref="Dispose"/>; all capture handlers are detached there.
/// </summary>
public sealed class AudioCaptureService : IAudioCapture
{
    private readonly List<(WasapiCapture Capture, TranscriptSource Source, Pcm16kConverter Converter)> _captures = [];
    private readonly object _gate = new();

    /// <summary>Raised on a capture thread with 16 kHz mono PCM16.</summary>
    public event Action<TranscriptSource, byte[]>? AudioAvailable;

    /// <summary>Raised when a device stops unexpectedly (unplugged, exclusive mode, …).</summary>
    public event Action<TranscriptSource, Exception?>? CaptureStopped;

    public bool IsRunning { get; private set; }

    public static IReadOnlyList<AudioDeviceInfo> ListOutputDevices() => List(DataFlow.Render);

    public static IReadOnlyList<AudioDeviceInfo> ListInputDevices() => List(DataFlow.Capture);

    private static IReadOnlyList<AudioDeviceInfo> List(DataFlow flow)
    {
        using var enumerator = new MMDeviceEnumerator();
        var result = new List<AudioDeviceInfo>();
        foreach (var device in enumerator.EnumerateAudioEndPoints(flow, DeviceState.Active))
        {
            using (device)
            {
                result.Add(new AudioDeviceInfo(device.ID, device.FriendlyName));
            }
        }
        return result;
    }

    public void Start(LiveTranscriptOptions options)
    {
        try
        {
            StartCore(options);
        }
        catch
        {
            Stop(); // stops any device that did start, outside _gate (see Stop)
            throw;
        }
    }

    private void StartCore(LiveTranscriptOptions options)
    {
        lock (_gate)
        {
            if (IsRunning)
            {
                return;
            }

            {
                using var enumerator = new MMDeviceEnumerator();
                if (options.IncludeSystemAudio)
                {
                    var render = Resolve(enumerator, DataFlow.Render, options.MeetingDeviceId);
                    Add(new WasapiLoopbackCapture(render), TranscriptSource.Meeting);
                }

                if (options.IncludeMicrophone)
                {
                    var mic = Resolve(enumerator, DataFlow.Capture, options.MicrophoneDeviceId);
                    Add(new WasapiCapture(mic), TranscriptSource.Microphone);
                }

                foreach (var c in _captures)
                {
                    c.Capture.StartRecording();
                }
                IsRunning = true;
            }
        }
    }

    public void Stop()
    {
        WasapiCapture[] detached;
        lock (_gate)
        {
            detached = DetachAll();
        }
        // Outside the lock: StopRecording waits for the capture thread, which may be inside
        // OnDataAvailable → Find() waiting for _gate. Holding _gate here would deadlock (UI freeze).
        StopDevices(detached);
    }

    public void Dispose() => Stop();

    private static MMDevice Resolve(MMDeviceEnumerator enumerator, DataFlow flow, string? id)
    {
        if (!string.IsNullOrEmpty(id))
        {
            try
            {
                var device = enumerator.GetDevice(id);
                if (device.State == DeviceState.Active)
                {
                    return device;
                }
                device.Dispose();
            }
            catch (Exception)
            {
                // Device gone → fall back to the Windows default.
            }
        }
        return enumerator.GetDefaultAudioEndpoint(flow, flow == DataFlow.Render ? Role.Multimedia : Role.Communications);
    }

    private void Add(WasapiCapture capture, TranscriptSource source)
    {
        var converter = new Pcm16kConverter(capture.WaveFormat);
        capture.DataAvailable += OnDataAvailable;
        capture.RecordingStopped += OnRecordingStopped;
        _captures.Add((capture, source, converter));
    }

    /// <summary>Under _gate: unhooks handlers and empties the list; devices are stopped later outside the lock.</summary>
    private WasapiCapture[] DetachAll()
    {
        var captures = _captures.Select(c => c.Capture).ToArray();
        foreach (var capture in captures)
        {
            capture.DataAvailable -= OnDataAvailable;
            capture.RecordingStopped -= OnRecordingStopped;
        }
        _captures.Clear();
        IsRunning = false;
        return captures;
    }

    private static void StopDevices(WasapiCapture[] captures)
    {
        foreach (var capture in captures)
        {
            try
            {
                capture.StopRecording();
            }
            catch (Exception)
            {
                // Already stopped / device removed.
            }
            capture.Dispose();
        }
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (e.BytesRecorded <= 0)
        {
            return;
        }
        var entry = Find(sender);
        if (entry is null)
        {
            return;
        }
        var pcm = entry.Value.Converter.Convert(e.Buffer.AsSpan(0, e.BytesRecorded));
        if (pcm.Length > 0)
        {
            AudioAvailable?.Invoke(entry.Value.Source, pcm);
        }
    }

    private void OnRecordingStopped(object? sender, StoppedEventArgs e)
    {
        var entry = Find(sender);
        if (entry is not null && IsRunning)
        {
            CaptureStopped?.Invoke(entry.Value.Source, e.Exception);
        }
    }

    private (WasapiCapture Capture, TranscriptSource Source, Pcm16kConverter Converter)? Find(object? sender)
    {
        lock (_gate)
        {
            foreach (var c in _captures)
            {
                if (ReferenceEquals(c.Capture, sender))
                {
                    return c;
                }
            }
        }
        return null;
    }
}
