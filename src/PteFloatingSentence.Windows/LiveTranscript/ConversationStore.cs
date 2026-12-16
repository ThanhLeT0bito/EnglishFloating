using System.IO;
using System.Text.Json;
using PteFloatingSentence.Core;

namespace PteFloatingSentence.Windows.LiveTranscript;

/// <summary>One JSON file per conversation under %AppData%\PteFloatingSentence\conversations.</summary>
public sealed class ConversationStore
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private readonly object _gate = new();

    public ConversationStore(string? directory = null)
    {
        Directory = directory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "PteFloatingSentence", "conversations");
    }

    public string Directory { get; }

    private string PathFor(Guid id) => Path.Combine(Directory, id.ToString("N") + ".json");

    public IReadOnlyList<ConversationRecord> List()
    {
        lock (_gate)
        {
            if (!System.IO.Directory.Exists(Directory))
            {
                return [];
            }
            var result = new List<ConversationRecord>();
            foreach (var file in System.IO.Directory.EnumerateFiles(Directory, "*.json"))
            {
                try
                {
                    var rec = JsonSerializer.Deserialize<ConversationRecord>(File.ReadAllText(file), Json);
                    if (rec is not null)
                    {
                        result.Add(rec with { Turns = rec.Turns ?? [] });
                    }
                }
                catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
                {
                }
            }
            return result.OrderByDescending(r => r.CreatedAt).ToList();
        }
    }

    public void Save(ConversationRecord record)
    {
        lock (_gate)
        {
            System.IO.Directory.CreateDirectory(Directory);
            var path = PathFor(record.Id);
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(record, Json));
            File.Move(tmp, path, overwrite: true);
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
}
