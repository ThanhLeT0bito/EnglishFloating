using NAudio.Wave;

namespace PteFloatingSentence.Windows.LiveTranscript;

/// <summary>Any captured format (float32 / PCM16 / PCM24 / PCM32, N channels, any rate) → 16 kHz mono PCM16.</summary>
internal sealed class Pcm16kConverter
{
    private const int TargetRate = 16000;
    private static readonly Guid IeeeFloatSubFormat = new("00000003-0000-0010-8000-00aa00389b71");
    private readonly WaveFormat _format;
    private readonly double _step;
    private double _position; // fractional read position carried across buffers

    public Pcm16kConverter(WaveFormat format)
    {
        _format = format;
        _step = (double)format.SampleRate / TargetRate;
    }

    public byte[] Convert(ReadOnlySpan<byte> input)
    {
        var channels = Math.Max(1, _format.Channels);
        var bytesPerSample = Math.Max(1, _format.BitsPerSample / 8);
        var frameBytes = bytesPerSample * channels;
        var frames = input.Length / frameBytes;
        if (frames == 0)
        {
            return [];
        }

        var mono = new float[frames];
        var isFloat = _format.Encoding == WaveFormatEncoding.IeeeFloat
            || (_format is WaveFormatExtensible ext && ext.SubFormat == IeeeFloatSubFormat);
        for (var f = 0; f < frames; f++)
        {
            float sum = 0;
            for (var ch = 0; ch < channels; ch++)
            {
                sum += ReadSample(input.Slice(f * frameBytes + ch * bytesPerSample, bytesPerSample), isFloat);
            }
            mono[f] = sum / channels;
        }

        var output = new List<byte>((int)(frames / _step) * 2 + 4);
        while (_position < frames)
        {
            var i = (int)_position;
            var frac = (float)(_position - i);
            var a = mono[i];
            var b = i + 1 < frames ? mono[i + 1] : mono[i];
            var v = Math.Clamp(a + (b - a) * frac, -1f, 1f);
            var s = (short)(v * short.MaxValue);
            output.Add((byte)(s & 0xFF));
            output.Add((byte)((s >> 8) & 0xFF));
            _position += _step;
        }
        _position -= frames;
        return output.ToArray();
    }

    private static float ReadSample(ReadOnlySpan<byte> b, bool isFloat) => b.Length switch
    {
        4 when isFloat => BitConverter.ToSingle(b),
        4 => BitConverter.ToInt32(b) / 2147483648f,
        3 => ((b[0] << 8) | (b[1] << 16) | (b[2] << 24)) / 2147483648f,
        2 => BitConverter.ToInt16(b) / 32768f,
        1 => (b[0] - 128) / 128f,
        _ => 0f,
    };
}
