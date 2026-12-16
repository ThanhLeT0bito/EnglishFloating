using System.Runtime.InteropServices;

namespace PteFloatingSentence.Windows.Infrastructure;

internal static class WindowsConversationVoice
{
    // Keep SAPI on the WPF dispatcher. The microphone and shutdown handlers cancel on that same thread.
    internal static async Task ReadAsync(string text, CancellationToken token)
    {
        const int asyncSpeech = 1, purge = 2, plainText = 16;
        token.ThrowIfCancellationRequested();
        var type = Type.GetTypeFromProgID("SAPI.SpVoice", throwOnError: true)!;
        dynamic voice = Activator.CreateInstance(type)!;
        try
        {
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
