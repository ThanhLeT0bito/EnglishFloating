using System.Runtime.InteropServices;

namespace PteFloatingSentence.Windows.Infrastructure;

internal static class WindowsConversationVoice
{
    // Keep SAPI on the WPF dispatcher. The microphone and shutdown handlers cancel on that same thread.
    internal static Task ReadAsync(string text, CancellationToken token) => SpeakAsync(text, token, false);
    internal static Task ReadEnglishAsync(string text, CancellationToken token) => SpeakAsync(text, token, true);

    private static async Task SpeakAsync(string text, CancellationToken token, bool english)
    {
        const int asyncSpeech = 1, purge = 2, plainText = 16;
        token.ThrowIfCancellationRequested();
        var type = Type.GetTypeFromProgID("SAPI.SpVoice", throwOnError: true)!;
        dynamic voice = Activator.CreateInstance(type)!;
        try
        {
            if (english)
            {
                dynamic voices = voice.GetVoices("Language=409");
                try
                {
                    if (voices.Count > 0)
                    {
                        dynamic first = voices.Item(0);
                        try { voice.Voice = first; }
                        finally { Marshal.ReleaseComObject((object)first); }
                    }
                }
                finally { Marshal.ReleaseComObject((object)voices); }
            }
            voice.Speak(text, asyncSpeech | plainText);
            using var stop = token.Register(() =>
            {
                try { voice.Speak("", asyncSpeech | purge | plainText); }
                catch (COMException ex) { System.Diagnostics.Trace.TraceWarning(ex.Message); }
            });
            while (!voice.WaitUntilDone(0))
                await Task.Delay(80, token);
        }
        finally
        {
            Marshal.FinalReleaseComObject((object)voice);
        }
    }
}
