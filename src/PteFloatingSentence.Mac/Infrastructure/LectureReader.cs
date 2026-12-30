using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Mac.Infrastructure;

/// <summary>Reads a lecture aloud once with the app's speech voice, from the offline cache when possible.</summary>
public sealed class LectureReader(ITtsService tts, IAudioCacheManager cache, Func<IAudioPlayer> newPlayer, Func<AppSettings> settings)
{
    /// <param name="started">Called when sound starts, so a slow download does not count as listening time.</param>
    public async Task ReadAsync(string text, Action started, CancellationToken token)
    {
        var voice = EdgeNeuralTtsService.ResolveVoice(settings().TtsVoice);
        var speed = settings().TtsSpeed;
        if (!cache.TryGetCachedAudio(text, voice, speed, out var path))
        {
            using var audio = await tts.SynthesizeSpeechAsync(text, voice, speed, token);
            await cache.SaveAudioAsync(text, voice, speed, audio, token);
            if (!cache.TryGetCachedAudio(text, voice, speed, out path))
                throw new IOException("The lecture audio could not be saved.");
        }
        token.ThrowIfCancellationRequested();
        var ended = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var player = newPlayer();
        using var cancellation = token.Register(() => { player.Stop(); ended.TrySetCanceled(token); });
        started();
        await player.PlayFileAsync(path, () => ended.TrySetResult(), error => ended.TrySetException(error));
        await ended.Task;
    }
}
