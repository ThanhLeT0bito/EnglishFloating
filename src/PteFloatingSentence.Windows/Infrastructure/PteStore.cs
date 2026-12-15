using System.IO;
using System.Text.Json;
using PteFloatingSentence.Core.Pte;

namespace PteFloatingSentence.Windows.Infrastructure;

public sealed class PteStore(string directory)
{
    public List<string> Warnings { get; } = [];

    private IEnumerable<T> Load<T>(string folder, Func<T,bool> valid) where T : class
    {
        var path = Path.Combine(directory, folder);
        if (!Directory.Exists(path)) yield break;
        foreach (var file in Directory.GetFiles(path, "*.json"))
        {
            T? item;
            try
            {
                item = JsonSerializer.Deserialize<T>(File.ReadAllText(file));
                if (item is null || !valid(item)) throw new InvalidDataException();
            }
            catch (Exception e) when (e is JsonException or InvalidDataException or IOException or UnauthorizedAccessException)
            {
                Warnings.Add($"Could not read {Path.GetFileName(file)}.");
                continue;
            }
            yield return item;
        }
    }

    public Passage[] Passages() => Load<Passage>("passages", p =>
        Guid.TryParseExact(p.Id, "N", out _) && Catalog.Validate(p).Length == 0).ToArray();

    public Attempt[] Attempts() => Load<Attempt>("attempts", a =>
        a.Id != Guid.Empty && !string.IsNullOrWhiteSpace(a.PassageId) && a.Revision > 0 &&
        !string.IsNullOrWhiteSpace(a.Mode) && a.Notes != null && a.SelectedIds != null && a.Answer != null &&
        a.SelfChecks != null && a.Connector != null).ToArray();

    public void Save(Passage p)
    {
        if (!Guid.TryParseExact(p.Id, "N", out var id) || Catalog.Validate(p).Length > 0)
            throw new InvalidDataException("Invalid passage.");
        Write("passages", $"{id:N}-{p.Revision}", p, false);
    }

    public void Save(Attempt a)
    {
        var path = Path.Combine(directory, "attempts", $"{a.Id:N}.json");
        if (File.Exists(path) && JsonSerializer.Deserialize<Attempt>(File.ReadAllText(path))?.SubmittedUtc != null)
            return;
        Write("attempts", a.Id.ToString("N"), a, true);
    }

    // A learner can reflect after checking, without changing the submitted answer.
    public void SaveSelfChecks(Guid id, string[] checks)
    {
        var path = Path.Combine(directory, "attempts", $"{id:N}.json");
        var saved = JsonSerializer.Deserialize<Attempt>(File.ReadAllText(path));
        if (saved?.SubmittedUtc == null || saved.Id != id)
            throw new InvalidDataException("Missing checked attempt.");
        Write("attempts", id.ToString("N"), saved with { SelfChecks = checks }, true);
    }

    private void Write<T>(string folder, string key, T item, bool replace)
    {
        var path = Directory.CreateDirectory(Path.Combine(directory, folder)).FullName;
        var temp = Path.Combine(path, $"{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(item));
            File.Move(temp, Path.Combine(path, key + ".json"), replace);
        }
        finally { File.Delete(temp); }
    }
}
