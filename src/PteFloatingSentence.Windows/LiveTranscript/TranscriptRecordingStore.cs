using System.IO;
using System.Text.Json;
using PteFloatingSentence.Core;

namespace PteFloatingSentence.Windows.LiveTranscript;

/// <summary>One JSON file per recording + options.json, under %AppData%\PteFloatingSentence\transcripts.</summary>
public sealed class TranscriptRecordingStore
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private readonly object _gate = new();

    public TranscriptRecordingStore(string? directory = null)
    {
        Directory = directory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "PteFloatingSentence", "transcripts");
    }

    public string Directory { get; }

    private string OptionsPath => Path.Combine(Directory, "options.json");

    private string PathFor(Guid id) => Path.Combine(Directory, id.ToString("N") + ".json");

    public IReadOnlyList<TranscriptRecording> List()
    {
        lock (_gate)
        {
            if (!System.IO.Directory.Exists(Directory))
            {
                return [];
            }
            var result = new List<TranscriptRecording>();
            foreach (var file in System.IO.Directory.EnumerateFiles(Directory, "*.json"))
            {
                if (Path.GetFileName(file).Equals("options.json", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                try
                {
                    var rec = JsonSerializer.Deserialize<TranscriptRecording>(File.ReadAllText(file), Json);
                    if (rec is not null)
                    {
                        result.Add(rec with { Lines = rec.Lines ?? [] });
                    }
                }
                catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
                {
                    // Skip damaged files.
                }
            }
            return result.OrderByDescending(r => r.CreatedAt).ToList();
        }
    }

    public void Save(TranscriptRecording recording)
    {
        lock (_gate)
        {
            System.IO.Directory.CreateDirectory(Directory);
            var path = PathFor(recording.Id);
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(recording, Json));
            File.Move(tmp, path, overwrite: true);
        }
    }

    public TranscriptRecording? Rename(Guid id, string newName)
    {
        lock (_gate)
        {
            var existing = List().FirstOrDefault(r => r.Id == id);
            if (existing is null)
            {
                return null;
            }
            var renamed = existing with { Name = TranscriptRecordingRules.NormalizeName(newName, existing.Name) };
            Save(renamed);
            return renamed;
        }
    }

    public void Delete(Guid id)
    {
        lock (_gate)
        {
            try
            {
                File.Delete(PathFor(id));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    public LiveTranscriptOptions LoadOptions()
    {
        try
        {
            if (File.Exists(OptionsPath))
            {
                return (JsonSerializer.Deserialize<LiveTranscriptOptions>(File.ReadAllText(OptionsPath), Json)
                        ?? LiveTranscriptOptions.Default).Normalize();
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
        }
        return LiveTranscriptOptions.Default;
    }

    public void SaveOptions(LiveTranscriptOptions options)
    {
        lock (_gate)
        {
            System.IO.Directory.CreateDirectory(Directory);
            File.WriteAllText(OptionsPath, JsonSerializer.Serialize(options.Normalize(), Json));
        }
    }
}
