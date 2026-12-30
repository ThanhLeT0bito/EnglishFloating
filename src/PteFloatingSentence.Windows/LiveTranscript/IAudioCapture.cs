using PteFloatingSentence.Core;

namespace PteFloatingSentence.Windows.LiveTranscript;

public sealed record AudioDeviceInfo(string Id, string Name);

/// <summary>Live audio input of one platform. Owner calls Stop/Dispose; no event is raised afterwards.</summary>
public interface IAudioCapture : IDisposable
{
    /// <summary>Raised on a background thread with 16 kHz mono PCM16.</summary>
    event Action<TranscriptSource, byte[]>? AudioAvailable;

    /// <summary>Raised when a device stops unexpectedly.</summary>
    event Action<TranscriptSource, Exception?>? CaptureStopped;

    void Start(LiveTranscriptOptions options);
}
