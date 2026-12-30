using System.IO;
using System.Runtime.InteropServices;
using PteFloatingSentence.Windows.LiveTranscript;
using Whisper.net;

namespace PteFloatingSentence.Windows.Infrastructure;

public static class RetellTranscriber
{
    public static bool Available => File.Exists(WhisperEngine.ModelPath);

    /// <summary>Recognizes one complete 16 kHz mono PCM16 recording using the installed meeting model.</summary>
    public static Task<string> TranscribeAsync(byte[] pcm, CancellationToken ct) => Task.Run(async () =>
    {
        ArgumentNullException.ThrowIfNull(pcm);
        if (pcm.Length % sizeof(short) != 0)
            throw new ArgumentException("Incomplete PCM16 sample.", nameof(pcm));
        if (pcm.AsSpan().IndexOfAnyExcept((byte)0) < 0)
            return string.Empty;
        if (!Available)
            throw new FileNotFoundException("Offline speech model is not installed.", WhisperEngine.ModelPath);

        var samples = ConvertSamples(pcm);
        using var factory = WhisperFactory.FromPath(WhisperEngine.ModelPath);
        await using var processor = factory.CreateBuilder().WithLanguage("en").Build();
        ct.ThrowIfCancellationRequested();

        var parts = new List<string>();
        await foreach (var segment in processor.ProcessAsync(samples, ct))
        {
            var text = segment.Text.Trim();
            if (text.Length > 0 && !text.Equals("[BLANK_AUDIO]", StringComparison.OrdinalIgnoreCase))
                parts.Add(text);
        }

        ct.ThrowIfCancellationRequested();
        return string.Join(" ", parts);
    }, ct);

    private static float[] ConvertSamples(byte[] pcm)
    {
        var samples = MemoryMarshal.Cast<byte, short>(pcm);
        var result = new float[samples.Length];
        for (var i = 0; i < samples.Length; i++)
            result[i] = samples[i] / 32768f;
        return result;
    }
}
