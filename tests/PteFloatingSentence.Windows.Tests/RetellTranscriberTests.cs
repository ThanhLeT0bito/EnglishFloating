using NAudio.Wave;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows.Tests;

[TestClass]
public class RetellTranscriberTests
{
    [TestMethod]
    public async Task SilentAnswerReturnsEmptyText()
    {
        Assert.AreEqual("", await RetellTranscriber.TranscribeAsync(new byte[32000], CancellationToken.None));
    }

    [TestMethod]
    public async Task AlreadyCancelledAnswerStopsBeforeModelLoad()
    {
        await Assert.ThrowsExceptionAsync<TaskCanceledException>(
            () => RetellTranscriber.TranscribeAsync([1, 0], new CancellationToken(true)));
    }

    [TestMethod]
    public async Task InstalledModelRecognizesTheEndOfASyntheticAnswer()
    {
        if (!RetellTranscriber.Available)
            Assert.Inconclusive("Local meeting model is not installed.");

        dynamic voice = Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpVoice", true)!)!;
        dynamic voices = voice.GetVoices("Language=409");
        if (voices.Count == 0)
            Assert.Inconclusive("No US English SAPI voice installed.");

        voice.Voice = voices.Item(0);
        var path = Path.GetTempFileName();
        try
        {
            dynamic output = Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpFileStream", true)!)!;
            output.Format.Type = 18; // SAFT16kHz16BitMono
            output.Open(path, 3, false); // SSFMCreateForWrite
            try
            {
                voice.AllowAudioOutputFormatChangesOnNextSet = false;
                voice.AudioOutputStream = output;
                voice.Speak("The lecture discussed the importance of clean water in our cities. The final example was about solar energy.");
            }
            finally
            {
                output.Close();
            }

            using var reader = new WaveFileReader(path);
            var pcm = new byte[reader.Length];
            reader.ReadExactly(pcm);
            var text = await RetellTranscriber.TranscribeAsync(pcm, CancellationToken.None);
            StringAssert.Contains(text.ToLowerInvariant(), "water");
            StringAssert.Contains(text.ToLowerInvariant(), "solar energy");
        }
        finally
        {
            File.Delete(path);
        }
    }
}
