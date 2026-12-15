using System.IO;
using System.Text.Json;
using NAudio.Wave;
using PteFloatingSentence.Core.Pte;

namespace PteFloatingSentence.Windows.Infrastructure;

public record RetellTake(Guid Id, string PassageId, int Revision, int Level, DateTimeOffset Started,
    string Notes, string Transcript, double Seconds, int Pauses)
{
    public string Label => $"{Started.ToLocalTime():g}   ·   Level {Level}   ·   {Seconds:0.0}s";
}

public sealed partial class PteStore
{
    private const string RetellFolder = "retell";
    public string AudioPath(Guid id) => Path.Combine(directory, RetellFolder, $"{id:N}.wav");

    public RetellTake[] Takes(Passage passage) => Load<RetellTake>(RetellFolder, take =>
        take.Id != Guid.Empty && take.Level is >= 1 and <= 5 && take.Notes != null && take.Transcript != null)
        .Where(t => t.PassageId == passage.Id && t.Revision == passage.Revision)
        .OrderByDescending(t => t.Started).ToArray();

    public void SaveTake(RetellTake take, byte[] pcm)
    {
        if (pcm.Length is 0 or > 1280000 || pcm.Length % 2 != 0)
            throw new InvalidDataException("No usable microphone audio.");
        Directory.CreateDirectory(Path.Combine(directory, RetellFolder));
        var path = AudioPath(take.Id);
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (var writer = new WaveFileWriter(stream, new WaveFormat(16000, 16, 1)))
                writer.Write(pcm, 0, pcm.Length);
            Write(RetellFolder, take.Id.ToString("N"), take, false);
        }
        catch
        {
            stream.Dispose();
            File.Delete(path);
            throw;
        }
    }

    public void UpdateTake(RetellTake take)
    {
        if (!File.Exists(AudioPath(take.Id))) throw new FileNotFoundException("Recording unavailable.");
        Write(RetellFolder, take.Id.ToString("N"), take, true);
    }

    public void DeleteTake(Guid id)
    {
        File.Delete(AudioPath(id));
        File.Delete(Path.Combine(directory, RetellFolder, $"{id:N}.json"));
    }

    public void SaveShorthand(string text) => Write("preferences", "shorthand", text, true);

    public string Shorthand()
    {
        string path = Path.Combine(directory, "preferences", "shorthand.json");
        return File.Exists(path) ? JsonSerializer.Deserialize<string>(File.ReadAllText(path)) ?? "" : "";
    }
}
