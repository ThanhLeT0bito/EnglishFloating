using System.Buffers.Binary;

namespace PteFloatingSentence.Core.Pte;

public static class RetellRules
{
    private static IEnumerable<Sentence> Clip(Passage p, bool shortClip) =>
        shortClip ? p.Sentences.Take(2) : p.Sentences;

    public static string Script(Passage p, bool shortClip) =>
        string.Join(" ", Clip(p, shortClip).Select(s => s.Text));

    public static string Hint(Passage p, int level)
    {
        if (level <= 0) return "";
        var keywords = string.Join(" · ", p.Ideas.Select(i => i.Aliases[0]));
        return level == 1 ? keywords :
            $"The speaker discussed … One key point was … Another detail was … Overall, …\n{keywords}";
    }

    public static string Feedback(Passage p, string transcript, bool shortClip)
    {
        var ideas = Clip(p, shortClip)
            .SelectMany(s => p.Ideas.Where(i => i.SentenceId == s.Id))
            .Select(i => (i.Meaning, Matched: FoundationRules.Match(i, transcript)))
            .ToArray();
        var summary = $"Keyword matches {ideas.Count(i => i.Matched)}/{ideas.Length}";
        var sources = ideas.Select(i => $"{(i.Matched ? "Matched" : "Review")} — {i.Meaning}");
        return string.Join("\n", sources.Prepend(summary));
    }

    // Estimate gaps in 16 kHz mono PCM16. Require 80 ms of sustained sound
    // so a short click neither bounds nor splits a pause.
    public static int LongPauses(byte[] pcm)
    {
        const int frameBytes = 320 * sizeof(short); // 20 ms
        const int minimumVoiceFrames = 4;
        const int pauseFrames = 50;
        const int rmsThreshold = 300;
        int pauses = 0, voiceFrames = 0, lastVoice = -1;
        for (int frame = 0; frame < pcm.Length / frameBytes; frame++)
        {
            var bytes = pcm.AsSpan(frame * frameBytes, frameBytes);
            long energy = 0;
            for (int offset = 0; offset < frameBytes; offset += sizeof(short))
            {
                var sample = BinaryPrimitives.ReadInt16LittleEndian(bytes[offset..]);
                energy += sample * sample;
            }

            if (energy < rmsThreshold * rmsThreshold * (frameBytes / sizeof(short)))
            {
                voiceFrames = 0;
                continue;
            }

            if (++voiceFrames < minimumVoiceFrames) continue;
            if (voiceFrames == minimumVoiceFrames && lastVoice >= 0 &&
                frame - minimumVoiceFrames - lastVoice >= pauseFrames)
                pauses++;
            lastVoice = frame;
        }
        return pauses;
    }
}
