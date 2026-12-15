using System.Collections.Concurrent;
using System.IO;
using System.Threading.Channels;
using PteFloatingSentence.Core;
using Whisper.net;
using Whisper.net.Ggml;

namespace PteFloatingSentence.Windows.LiveTranscript;

/// <summary>
/// Offline speech-to-text engine built on Whisper.net (ggml base.en).
/// Buffers 16 kHz mono PCM16 per source, segments speech with a simple energy VAD,
/// and transcribes finished chunks sequentially on a single background consumer.
/// </summary>
public sealed class WhisperEngine : ITranscriptionEngine
{
    private const int SampleRate = 16_000;
    private const int FrameMs = 30;
    private const int FrameSamples = SampleRate * FrameMs / 1000; // 480 samples / 30 ms
    private const double RmsThreshold = 500.0;                    // int16 RMS energy gate
    private const int SilenceToFinishMs = 400;                   // trailing silence that ends a chunk
    private const int MaxChunkMs = 4_000;                        // hard cap per chunk
    private const int MinSpeechMs = 400;                         // drop chunks with less speech

    private const int MaxChunkSamples = SampleRate * MaxChunkMs / 1000;
    private const int MinSpeechSamples = SampleRate * MinSpeechMs / 1000;
    private const int SilenceFramesToFinish = SilenceToFinishMs / FrameMs;

    private static readonly string[] HallucinationMarkers =
    [
        "[blank_audio]", "(blank_audio)", "[silence]", "(silence)",
        "(music)", "[music]", "[ music ]", "(applause)", "[applause]",
        "[noise]", "(noise)", "[sound]", "(sound)",
    ];

    private readonly SemaphoreSlim _processGate = new(1, 1);
    private readonly ConcurrentDictionary<TranscriptSource, SourceBuffer> _buffers = new();
    private readonly Channel<Chunk> _chunks = Channel.CreateUnbounded<Chunk>(
        new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });

    private readonly object _lifecycleLock = new();

    private WhisperFactory? _factory;
    private WhisperProcessor? _processor;
    private CancellationTokenSource? _cts;
    private Task? _consumer;
    private DateTime _startUtc;
    private bool _faultRaised;
    private bool _stopped;

    /// <inheritdoc />
    public string Name => "Whisper (offline)";

    /// <inheritdoc />
    public event Action<TranscriptResult>? ResultReceived;

    /// <inheritdoc />
    public event Action<string>? StatusChanged;

    /// <inheritdoc />
    public event Action<Exception>? Faulted;

    internal static string ModelPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PteFloatingSentence", "whisper", "ggml-base.en.bin");

    /// <inheritdoc />
    public async Task StartAsync(IReadOnlyList<TranscriptSource> sources, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sources);

        _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _startUtc = DateTime.UtcNow;

        foreach (var source in sources)
        {
            _buffers.TryAdd(source, new SourceBuffer());
        }

        var modelPath = ModelPath;
        if (!File.Exists(modelPath))
        {
            await EnsureModelDownloadedAsync(modelPath, _cts.Token).ConfigureAwait(false);
        }

        _factory = WhisperFactory.FromPath(modelPath);
        _processor = _factory.CreateBuilder().WithLanguage("en").Build();

        _consumer = Task.Run(() => ConsumeAsync(_cts.Token));

        StatusChanged?.Invoke("Listening (offline)");
    }

    /// <summary>Downloads the ggml base.en model to a temp file, then atomically renames it into place.</summary>
    private async Task EnsureModelDownloadedAsync(string modelPath, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(modelPath)!);
        var tempPath = modelPath + ".tmp";

        try
        {
            StatusChanged?.Invoke("Downloading speech model…");

            await using var remote = await WhisperGgmlDownloader.Default
                .GetGgmlModelAsync(GgmlType.BaseEn, QuantizationType.NoQuantization, cancellationToken)
                .ConfigureAwait(false);

            await using (var file = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                var total = remote.CanSeek ? remote.Length : -1L;
                if (total > 0)
                {
                    await CopyWithProgressAsync(remote, file, total, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    await remote.CopyToAsync(file, cancellationToken).ConfigureAwait(false);
                }
            }

            if (File.Exists(modelPath))
            {
                File.Delete(modelPath);
            }

            File.Move(tempPath, modelPath);
        }
        catch
        {
            TryDeleteTemp(tempPath);
            throw;
        }
    }

    /// <summary>Copies the stream reporting "Downloading speech model NN%" as it progresses.</summary>
    private async Task CopyWithProgressAsync(Stream source, Stream destination, long total, CancellationToken cancellationToken)
    {
        var buffer = new byte[81_920];
        long copied = 0;
        var lastPercent = -1;
        int read;
        while ((read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
        {
            await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            copied += read;

            var percent = (int)(copied * 100 / total);
            if (percent != lastPercent)
            {
                lastPercent = percent;
                StatusChanged?.Invoke($"Downloading speech model {percent}%");
            }
        }
    }

    private static void TryDeleteTemp(string tempPath)
    {
        try
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
        catch
        {
            // Best effort cleanup; ignore.
        }
    }

    /// <inheritdoc />
    public void PushAudio(TranscriptSource source, ReadOnlySpan<byte> pcm16)
    {
        if (pcm16.IsEmpty)
        {
            return;
        }

        var buffer = _buffers.GetOrAdd(source, _ => new SourceBuffer());
        var samples = pcm16.Length / 2;
        var completed = new List<Chunk>();

        lock (buffer.Sync)
        {
            for (var i = 0; i < samples; i++)
            {
                // Little-endian PCM16 → int16.
                var sample = (short)(pcm16[i * 2] | (pcm16[(i * 2) + 1] << 8));
                buffer.Frame.Add(sample);

                if (buffer.Frame.Count < FrameSamples)
                {
                    continue;
                }

                AdvanceFrame(source, buffer, completed);
            }
        }

        foreach (var chunk in completed)
        {
            _chunks.Writer.TryWrite(chunk);
        }
    }

    /// <summary>Processes one complete 30 ms frame through the VAD state machine.</summary>
    private void AdvanceFrame(TranscriptSource source, SourceBuffer buffer, List<Chunk> completed)
    {
        var isSpeech = Rms(buffer.Frame) > RmsThreshold;

        if (isSpeech)
        {
            if (!buffer.InChunk)
            {
                buffer.InChunk = true;
                buffer.ChunkStartOffset = buffer.ElapsedSeconds;
                buffer.SpeechSamples = 0;
            }

            buffer.Samples.AddRange(buffer.Frame);
            buffer.SpeechSamples += buffer.Frame.Count;
            buffer.SilenceFrames = 0;
        }
        else if (buffer.InChunk)
        {
            buffer.Samples.AddRange(buffer.Frame);
            buffer.SilenceFrames++;
        }

        buffer.ElapsedSeconds += FrameMs / 1000.0;

        var reachedMax = buffer.InChunk && buffer.Samples.Count >= MaxChunkSamples;
        var endedBySilence = buffer.InChunk && buffer.SilenceFrames >= SilenceFramesToFinish;

        if (reachedMax || endedBySilence)
        {
            FinishChunk(source, buffer, completed);
        }

        buffer.Frame.Clear();
    }

    /// <summary>Emits the current chunk if it holds enough speech, then resets chunk state.</summary>
    private static void FinishChunk(TranscriptSource source, SourceBuffer buffer, List<Chunk> completed)
    {
        if (buffer.SpeechSamples >= MinSpeechSamples && buffer.Samples.Count > 0)
        {
            completed.Add(new Chunk(source, buffer.ChunkStartOffset, buffer.Samples.ToArray()));
        }

        buffer.Samples.Clear();
        buffer.InChunk = false;
        buffer.SilenceFrames = 0;
        buffer.SpeechSamples = 0;
    }

    private static double Rms(List<short> frame)
    {
        if (frame.Count == 0)
        {
            return 0;
        }

        double sum = 0;
        foreach (var s in frame)
        {
            sum += (double)s * s;
        }

        return Math.Sqrt(sum / frame.Count);
    }

    /// <summary>Single background consumer: converts chunks to float samples and transcribes them in order.</summary>
    private async Task ConsumeAsync(CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var chunk in _chunks.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
            {
                await TranscribeChunkAsync(chunk, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Expected on stop.
        }
        catch (Exception ex)
        {
            RaiseFaultOnce(ex);
        }
    }

    private async Task TranscribeChunkAsync(Chunk chunk, CancellationToken cancellationToken)
    {
        var processor = _processor;
        if (processor is null)
        {
            return;
        }

        var samples = ToFloat(chunk.Samples);

        await _processGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await foreach (var segment in processor.ProcessAsync(samples, cancellationToken).ConfigureAwait(false))
            {
                EmitSegment(chunk, segment);
            }
        }
        finally
        {
            _processGate.Release();
        }
    }

    /// <summary>Builds a final result from one segment, spreading its time range evenly across its words.</summary>
    private void EmitSegment(Chunk chunk, SegmentData segment)
    {
        var text = segment.Text?.Trim();
        if (string.IsNullOrEmpty(text) || IsHallucination(text))
        {
            return;
        }

        var tokens = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0)
        {
            return;
        }

        var chunkStart = chunk.StartOffsetSeconds;
        var segStart = chunkStart + segment.Start.TotalSeconds;
        var segEnd = chunkStart + segment.End.TotalSeconds;
        if (segEnd < segStart)
        {
            segEnd = segStart;
        }

        var span = (segEnd - segStart) / tokens.Length;
        var words = new List<TranscriptWord>(tokens.Length);
        for (var i = 0; i < tokens.Length; i++)
        {
            var start = segStart + (span * i);
            var end = segStart + (span * (i + 1));
            words.Add(new TranscriptWord(tokens[i], start, end, Speaker: -1));
        }

        ResultReceived?.Invoke(new TranscriptResult(chunk.Source, IsFinal: true, words));
    }

    private static bool IsHallucination(string text)
    {
        var normalized = text.Trim().ToLowerInvariant();
        foreach (var marker in HallucinationMarkers)
        {
            if (normalized == marker)
            {
                return true;
            }
        }

        return false;
    }

    private static float[] ToFloat(short[] samples)
    {
        var result = new float[samples.Length];
        for (var i = 0; i < samples.Length; i++)
        {
            result[i] = samples[i] / 32768f;
        }

        return result;
    }

    private void RaiseFaultOnce(Exception ex)
    {
        lock (_lifecycleLock)
        {
            if (_faultRaised)
            {
                return;
            }

            _faultRaised = true;
        }

        _chunks.Writer.TryComplete();
        Faulted?.Invoke(ex);
    }

    /// <inheritdoc />
    public async Task StopAsync()
    {
        CancellationTokenSource? cts;
        Task? consumer;

        lock (_lifecycleLock)
        {
            if (_stopped)
            {
                return;
            }

            _stopped = true;
            cts = _cts;
            consumer = _consumer;
        }

        _chunks.Writer.TryComplete();
        cts?.Cancel();

        if (consumer is not null)
        {
            try
            {
                await consumer.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Expected on cancellation.
            }
        }

        if (_processor is not null)
        {
            await _processor.DisposeAsync().ConfigureAwait(false);
            _processor = null;
        }

        _factory?.Dispose();
        _factory = null;

        cts?.Dispose();
        _cts = null;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await StopAsync().ConfigureAwait(false);
        _processGate.Dispose();
    }

    /// <summary>A finished speech segment ready for transcription.</summary>
    private readonly record struct Chunk(TranscriptSource Source, double StartOffsetSeconds, short[] Samples);

    /// <summary>Per-source VAD/accumulation state; guarded by <see cref="Sync"/>.</summary>
    private sealed class SourceBuffer
    {
        public object Sync { get; } = new();
        public List<short> Frame { get; } = new(FrameSamples);
        public List<short> Samples { get; } = [];
        public bool InChunk { get; set; }
        public int SilenceFrames { get; set; }
        public int SpeechSamples { get; set; }
        public double ChunkStartOffset { get; set; }
        public double ElapsedSeconds { get; set; }
    }
}
