namespace PteFloatingSentence.Core;

/// <summary>A piece of 16 kHz mono speech and where it starts in the stream.</summary>
public sealed record SpeechChunk(double StartSeconds, short[] Samples);

/// <summary>
/// Splits a live PCM16 stream into short pieces for a speech model, using a simple energy gate. Keeps a little audio
/// from before the speech, since words often start quietly, and splits long speech at its quietest moment rather
/// than inside a word. Not thread-safe.
/// </summary>
public sealed class SpeechChunker
{
    private const int SampleRate = 16_000;
    private const int FrameSamples = SampleRate * 30 / 1000; // 30 ms
    private const double RmsThreshold = 500;
    private const int LeadFrames = 10;                        // 300 ms kept from before the speech
    private const int SilenceFramesToFinish = 13;             // about 400 ms ends a chunk
    private const int MaxFrames = 133;                        // about 4 s
    private const int SplitSearchFrames = 40;                 // look for a quiet moment in the last 1.2 s
    private const int MinSpeechFrames = 7;                    // about 200 ms: a short "yes" counts, a click does not

    private readonly List<short> _partial = new(FrameSamples);
    private readonly List<(short[] Samples, double Rms)> _frames = [];
    private bool _speaking;
    private int _silence;
    private long _position; // frames read so far

    /// <summary>Adds little-endian PCM16 and returns the chunks it completed.</summary>
    public IReadOnlyList<SpeechChunk> Push(ReadOnlySpan<byte> pcm16)
    {
        List<SpeechChunk> completed = [];
        for (var i = 0; i + 1 < pcm16.Length; i += 2)
        {
            _partial.Add((short)(pcm16[i] | (pcm16[i + 1] << 8)));
            if (_partial.Count == FrameSamples) AddFrame(completed);
        }
        return completed;
    }

    /// <summary>Ends the stream and returns the speech still waiting for a pause, or null.</summary>
    public SpeechChunk? Finish()
    {
        var chunk = _speaking ? Take(_frames.Count) : null;
        _frames.Clear();
        _partial.Clear();
        _speaking = false;
        _silence = 0;
        return chunk;
    }

    private void AddFrame(List<SpeechChunk> completed)
    {
        var samples = _partial.ToArray();
        _partial.Clear();
        double sum = 0;
        foreach (var sample in samples) sum += (double)sample * sample;
        var rms = Math.Sqrt(sum / samples.Length);
        _frames.Add((samples, rms));
        _position++;

        if (rms > RmsThreshold)
        {
            _speaking = true;
            _silence = 0;
        }
        else if (!_speaking)
        {
            if (_frames.Count > LeadFrames) _frames.RemoveAt(0);
            return;
        }
        else _silence++;

        SpeechChunk? chunk;
        if (_silence >= SilenceFramesToFinish)
        {
            chunk = Take(_frames.Count);
            _speaking = false;
            _silence = 0;
        }
        else if (_frames.Count >= MaxFrames) chunk = Take(QuietestSplit());
        else return;
        if (chunk != null) completed.Add(chunk);
    }

    private int QuietestSplit()
    {
        var best = _frames.Count - 1;
        for (var i = best - 1; i >= _frames.Count - SplitSearchFrames; i--)
            if (_frames[i].Rms < _frames[best].Rms) best = i;
        return best + 1;
    }

    /// <summary>Removes the first frames and returns them, or null when they hold too little speech.</summary>
    private SpeechChunk? Take(int count)
    {
        var start = (_position - _frames.Count) * FrameSamples / (double)SampleRate;
        var taken = _frames.GetRange(0, count);
        _frames.RemoveRange(0, count);
        return taken.Count(f => f.Rms > RmsThreshold) < MinSpeechFrames ? null
            : new SpeechChunk(start, taken.SelectMany(f => f.Samples).ToArray());
    }
}
