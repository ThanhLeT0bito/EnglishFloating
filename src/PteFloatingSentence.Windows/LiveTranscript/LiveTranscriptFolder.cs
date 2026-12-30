using System.IO;

namespace PteFloatingSentence.Windows.LiveTranscript;

/// <summary>Per-user folder for the speech model and the diagnostic log, next to each app's other local data.</summary>
internal static class LiveTranscriptFolder
{
    /// <summary>Tests point this at a temporary folder.</summary>
    public static string Local { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        OperatingSystem.IsMacOS() ? "EnglishFloating" : "PteFloatingSentence");
}
