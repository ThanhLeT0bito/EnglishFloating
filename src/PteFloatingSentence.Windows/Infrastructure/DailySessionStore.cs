using System.IO;
using System.Text.Json;
using PteFloatingSentence.Core;

namespace PteFloatingSentence.Windows.Infrastructure;

/// <summary>One local session, containing source keys and results only. A null path is in-memory.</summary>
public sealed class DailySessionStore(string? path = null)
{
    private DailySession? _memory;
    public bool RecoveredInvalidFile { get; private set; }

    public DailySession? Load()
    {
        if (path is null) return _memory;
        try
        {
            var session = JsonSerializer.Deserialize<DailySession>(File.ReadAllText(path));
            if (session is not { Items.Count: > 0 and <= 64, Results: not null, Minutes: 5 or 10 or 20 or 30 }
                || session.Day == default || session.Cursor > session.Items.Count
                || session.Items.Any(i => i is null || !Enum.IsDefined(i.Kind) || i.AttemptId == Guid.Empty ||
                    string.IsNullOrWhiteSpace(i.SourceKey))
                || session.Items.DistinctBy(i => i.AttemptId).Count() != session.Items.Count
                || session.Results.Any(r => !Enum.IsDefined(r)))
                throw new JsonException();
            return session;
        }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
        catch (JsonException)
        {
            File.Move(path, path + ".invalid", true);
            RecoveredInvalidFile = true;
            return null;
        }
    }

    public void Save(DailySession session)
    {
        if (path is null) { _memory = session; return; }
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(session));
            File.Move(temp, path, true);
            RecoveredInvalidFile = false;
        }
        finally { File.Delete(temp); }
    }
}
