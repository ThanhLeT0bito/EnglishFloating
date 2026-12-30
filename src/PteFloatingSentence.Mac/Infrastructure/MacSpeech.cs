using System.Diagnostics;

namespace PteFloatingSentence.Mac.Infrastructure;

/// <summary>Reads text with the voices built into macOS, for when the online voice is unavailable.</summary>
internal static class MacSpeech
{
    private const string EnglishVoice = "Samantha";

    public static async Task ReadAsync(string text, CancellationToken token)
    {
        // The Mac's default voice may not speak English, so use it only when the English one is missing.
        if (await SayAsync(["-v", EnglishVoice], text, token) != 0 && await SayAsync([], text, token) != 0)
            throw new InvalidOperationException("the macOS voice is unavailable.");
    }

    private static async Task<int> SayAsync(string[] arguments, string text, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var info = new ProcessStartInfo("/usr/bin/say", arguments) { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardError = true };
        using var process = Process.Start(info) ?? throw new InvalidOperationException("the macOS voice is unavailable.");
        using var stop = token.Register(() => { try { process.Kill(); } catch (InvalidOperationException) { } });
        try
        {
            await process.StandardInput.WriteAsync(text);
            process.StandardInput.Close();
        }
        catch (IOException) { /* say already exited; its exit code tells why */ }
        await process.WaitForExitAsync(CancellationToken.None);
        token.ThrowIfCancellationRequested();
        return process.ExitCode;
    }
}
