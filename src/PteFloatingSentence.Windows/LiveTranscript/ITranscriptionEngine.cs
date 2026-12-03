using PteFloatingSentence.Core;

namespace PteFloatingSentence.Windows.LiveTranscript;

/// <summary>
/// Speech-to-text engine fed with 16 kHz mono PCM16 audio per source.
/// Events may be raised on any thread; consumers marshal to the UI thread.
/// Owner must call <see cref="StopAsync"/> (or DisposeAsync) and unsubscribe events.
/// </summary>
public interface ITranscriptionEngine : IAsyncDisposable
{
    string Name { get; }

    event Action<TranscriptResult>? ResultReceived;

    /// <summary>Human readable status, e.g. "Connecting…", "Listening", "Downloading model 40%".</summary>
    event Action<string>? StatusChanged;

    /// <summary>Unrecoverable failure; the owner may switch to another engine.</summary>
    event Action<Exception>? Faulted;

    /// <param name="sources">Sources that will be pushed (Meeting, optionally Microphone).</param>
    Task StartAsync(IReadOnlyList<TranscriptSource> sources, CancellationToken cancellationToken);

    /// <summary>Raw little-endian PCM16, 16 kHz, mono.</summary>
    void PushAudio(TranscriptSource source, ReadOnlySpan<byte> pcm16);

    Task StopAsync();
}
