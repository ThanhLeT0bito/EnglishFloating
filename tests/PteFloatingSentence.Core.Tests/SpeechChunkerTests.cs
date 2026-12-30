using Microsoft.VisualStudio.TestTools.UnitTesting;
using PteFloatingSentence.Core;

namespace PteFloatingSentence.Core.Tests;

[TestClass]
public sealed class SpeechChunkerTests
{
    private static byte[] Tone(double seconds, short level) =>
        Enumerable.Range(0, (int)(seconds * 16000)).SelectMany(i => BitConverter.GetBytes(i % 2 == 0 ? level : (short)-level)).ToArray();

    private static double Seconds(SpeechChunk chunk) => chunk.Samples.Length / 16000.0;

    [TestMethod]
    public void PauseEndsChunkAndKeepsQuietStart()
    {
        var chunker = new SpeechChunker();
        Assert.AreEqual(0, chunker.Push(Tone(1.5, 100)).Count);
        Assert.AreEqual(0, chunker.Push(Tone(0.9, 3000)).Count);
        var chunk = chunker.Push(Tone(1.5, 0)).Single();
        Assert.AreEqual(1.23, chunk.StartSeconds, 0.05);
        Assert.AreEqual((short)100, chunk.Samples[0]);
        Assert.IsNull(chunker.Finish());
    }

    [TestMethod]
    public void FinishReturnsSpeechStillWaitingForAPause()
    {
        var chunker = new SpeechChunker();
        Assert.AreEqual(0, chunker.Push(Tone(0.6, 3000)).Count);
        Assert.AreEqual(0.6, Seconds(chunker.Finish()!), 0.03);
        Assert.IsNull(chunker.Finish());
    }

    [TestMethod]
    public void LongSpeechSplitsAtTheQuietestMomentWithoutLosingAudio()
    {
        var chunker = new SpeechChunker();
        var chunks = new[] { Tone(3.3, 3000), Tone(0.12, 700), Tone(1.8, 3000) }.SelectMany(p => chunker.Push(p)).ToList();
        Assert.AreEqual(1, chunks.Count);
        Assert.AreEqual(3.36, Seconds(chunks[0]), 0.1);
        var rest = chunker.Finish()!;
        Assert.AreEqual(Seconds(chunks[0]), rest.StartSeconds, 0.001);
        Assert.AreEqual(5.22, Seconds(chunks[0]) + Seconds(rest), 0.03);
    }

    [TestMethod]
    [DataRow(0.09, false)]
    [DataRow(0.3, true)]
    public void ShortWordCountsButClickDoesNot(double seconds, bool expected)
    {
        var chunker = new SpeechChunker();
        chunker.Push(Tone(seconds, 3000));
        Assert.AreEqual(expected, chunker.Push(Tone(1, 0)).Count == 1);
    }
}
