using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows.Tests;

[TestClass]
public sealed class RetellRecorderTests
{
    [TestMethod]
    public void StartUsesSelectedMicrophoneAndStopReturnsOnlyItsPcmOnce()
    {
        var input = new FakeInput();
        using var recorder = new RetellRecorder(input.Open, () => "usb");
        Assert.IsNull(input.Options);
        recorder.Start();
        Assert.IsTrue(input.Options!.IncludeMicrophone);
        Assert.IsFalse(input.Options.IncludeSystemAudio);
        Assert.AreEqual("usb", input.Options.MicrophoneDeviceId);
        input.Audio(TranscriptSource.Meeting, [9, 9]);
        input.Audio(TranscriptSource.Microphone, [1, 2]);
        input.Audio(TranscriptSource.Microphone, [3, 4]);
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 4 }, recorder.Stop());
        Assert.AreEqual(0, recorder.Stop().Length);
        Assert.AreEqual(1, input.Disposals);
    }

    [TestMethod]
    public void ClipsLastBufferAtFortySeconds()
    {
        var input = new FakeInput();
        using var recorder = new RetellRecorder(input.Open, () => null);
        recorder.Start();
        input.Audio(TranscriptSource.Microphone, new byte[1_279_998]);
        input.Audio(TranscriptSource.Microphone, [1, 2, 3, 4]);
        input.Audio(TranscriptSource.Microphone, [5, 6]);
        var pcm = recorder.Stop();
        Assert.AreEqual(1_280_000, pcm.Length);
        Assert.AreEqual((byte)2, pcm[^1]);
    }

    [TestMethod]
    public void DisposeCancelsAndIgnoresLateCallbacks()
    {
        var input = new FakeInput();
        var recorder = new RetellRecorder(input.Open, () => null);
        recorder.Interrupted += () => Assert.Fail();
        recorder.Start();
        input.Audio(TranscriptSource.Microphone, [1, 2]);
        recorder.Dispose();
        recorder.Dispose();
        input.Audio(TranscriptSource.Microphone, [3, 4]);
        input.Stopped(TranscriptSource.Microphone, null);
        Assert.AreEqual(0, recorder.Stop().Length);
        Assert.AreEqual(1, input.Disposals);
        Assert.ThrowsException<ObjectDisposedException>(recorder.Start);
    }

    [TestMethod]
    public void OnlyCurrentMicrophoneLossInterruptsAndPreservesPartialRecording()
    {
        var input = new FakeInput();
        using var recorder = new RetellRecorder(input.Open, () => null);
        int count = 0;
        recorder.Interrupted += () => count++;
        recorder.Start();
        var staleAudio = input.Audio;
        var staleStop = input.Stopped;
        recorder.Stop();
        recorder.Start();
        staleAudio(TranscriptSource.Microphone, [9, 9]);
        staleStop(TranscriptSource.Microphone, null);
        input.Stopped(TranscriptSource.Meeting, null);
        Assert.AreEqual(0, count);
        input.Audio(TranscriptSource.Microphone, [1, 2]);
        input.Stopped(TranscriptSource.Microphone, new InvalidOperationException());
        input.Stopped(TranscriptSource.Microphone, null);
        Assert.AreEqual(1, count);
        CollectionAssert.AreEqual(new byte[] { 1, 2 }, recorder.Stop());
    }

    private sealed class FakeInput : IDisposable
    {
        public LiveTranscriptOptions? Options;
        public Action<TranscriptSource, byte[]> Audio = null!;
        public Action<TranscriptSource, Exception?> Stopped = null!;
        public int Disposals;

        public IDisposable Open(LiveTranscriptOptions options, Action<TranscriptSource, byte[]> audio,
            Action<TranscriptSource, Exception?> stopped)
        {
            Options = options;
            Audio = audio;
            Stopped = stopped;
            return this;
        }

        public void Dispose() => Disposals++;
    }
}
