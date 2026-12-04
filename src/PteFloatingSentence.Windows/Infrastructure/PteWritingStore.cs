using System.IO;
using System.Text.Json;
using PteFloatingSentence.Core;

namespace PteFloatingSentence.Windows.Infrastructure;

public interface IPteWritingStore
{
    PteWritingBook Load();
    void Save(PteWritingBook book);
}

/// <summary>Keeps the saved situations in memory only (tests and fallback).</summary>
public sealed class InMemoryPteWritingStore : IPteWritingStore
{
    private PteWritingBook _book;

    public InMemoryPteWritingStore(PteWritingBook? book = null)
    {
        _book = book ?? PteWritingBook.Empty;
    }

    public int SaveCount { get; private set; }

    public PteWritingBook Load() => _book;

    public void Save(PteWritingBook book)
    {
        _book = book;
        SaveCount++;
    }
}

/// <summary>
/// Stores the saved situations as writing-essays.json next to settings.json. A file that cannot be read is never
/// overwritten: a broken one is kept as writing-essays.bad-*.json, and one that is locked makes this run read-only.
/// Mirrors <see cref="JsonWritingHistoryStore"/>'s load/backup/read-only behaviour.
/// </summary>
public sealed class JsonPteWritingStore : IPteWritingStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = false,
        // A number saved as text (e.g. edited by hand) should not make the whole book unreadable.
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString
    };

    private bool _readOnly;

    public JsonPteWritingStore(string? filePath = null)
    {
        FilePath = filePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PteFloatingSentence",
            "writing-essays.json");
    }

    public string FilePath { get; }

    /// <summary>The copy of a broken file kept by the last load, or null.</summary>
    public string? BackupPath { get; private set; }

    /// <summary>True when the file could not be read (e.g. locked), so this run does not write over it.</summary>
    public bool IsReadOnly => _readOnly;

    public PteWritingBook Load()
    {
        try
        {
            if (!File.Exists(FilePath))
                return PteWritingBook.Empty;
            return JsonSerializer.Deserialize<PteWritingBook>(ReadWithRetry(), Options) ?? PteWritingBook.Empty;
        }
        catch (Exception error) when (error is JsonException or NotSupportedException or ArgumentException)
        {
            // Broken content: keep it aside so starting over does not destroy the learner's saved situations.
            KeepBrokenFile();
            return PteWritingBook.Empty;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _readOnly = true;
            return PteWritingBook.Empty;
        }
    }

    /// <summary>Reads the file, waiting a little when another program (antivirus, OneDrive) briefly holds it.</summary>
    private string ReadWithRetry()
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return File.ReadAllText(FilePath);
            }
            catch (IOException) when (attempt < 4)
            {
                Thread.Sleep(150 * attempt);
            }
        }
    }

    private void KeepBrokenFile()
    {
        try
        {
            var directory = Path.GetDirectoryName(FilePath) ?? string.Empty;
            var backup = Path.Combine(directory, $"{Path.GetFileNameWithoutExtension(FilePath)}.bad-{DateTime.Now:yyyyMMdd-HHmmss}{Path.GetExtension(FilePath)}");
            File.Move(FilePath, backup, overwrite: false);
            BackupPath = backup;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Could not move it: do not write over it either.
            _readOnly = true;
        }
    }

    public void Save(PteWritingBook book)
    {
        if (_readOnly)
            return;

        try
        {
            var directory = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            var temp = FilePath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(book, Options));
            File.Move(temp, FilePath, overwrite: true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // The saved book is a convenience; losing one write must not break practice.
        }
    }
}

/// <summary>One topic's saved situations for a level, newest activity first.</summary>
public sealed record PteTopicGroup(string TopicKey, string TopicName, IReadOnlyList<PteTask> Tasks);

/// <summary>
/// The learner's library of saved PTE Writing situations, shared by the PTE page and its editor. Every change is
/// trimmed (<see cref="PteTaskRules.Trim"/>), saved at once and announced through <see cref="Changed"/>. Use it from
/// the UI thread only; it takes no lock. It holds no subscriptions of its own, so there is nothing for it to dispose:
/// a subscriber to <see cref="Changed"/> owns its handler and must unsubscribe (-=) when it goes away.
/// </summary>
public sealed class PteWritingLibrary
{
    private readonly IPteWritingStore _store;
    private readonly Func<DateTimeOffset> _clock;

    public PteWritingLibrary(IPteWritingStore store, Func<DateTimeOffset>? clock = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _clock = clock ?? (() => DateTimeOffset.Now);
        // A hand-edited or older file may hold explicit nulls; make it safe before trimming.
        Current = PteTaskRules.Trim(PteTaskRules.Normalize(_store.Load()));
    }

    public static PteWritingLibrary InMemory() => new(new InMemoryPteWritingStore());

    public PteWritingBook Current { get; private set; }

    public DateTimeOffset Now => _clock();

    /// <summary>Raised after each saved change. Subscribers own their handler and must unsubscribe when they go away.</summary>
    public event Action? Changed;

    /// <summary>The saved situation with this id, or null.</summary>
    public PteTask? Find(Guid id) => Current.Tasks.FirstOrDefault(task => task.Id == id);

    /// <summary>Saves a new situation. Throws when a situation with the same id already exists.</summary>
    public void AddTask(PteTask task)
    {
        ArgumentNullException.ThrowIfNull(task);
        if (Current.Tasks.Any(existing => existing.Id == task.Id))
            throw new InvalidOperationException($"A situation with id {task.Id} already exists.");
        Replace(Current with { Tasks = Current.Tasks.Append(task).ToList() });
    }

    /// <summary>Appends an attempt to a situation. An unknown id does nothing (no save, no change event).</summary>
    public void AddAttempt(Guid taskId, PteAttempt attempt)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        if (Current.Tasks.All(task => task.Id != taskId))
            return;
        Replace(PteTaskRules.AddAttempt(Current, taskId, attempt));
    }

    /// <summary>Removes a situation. An unknown id does nothing (no save, no change event).</summary>
    public void DeleteTask(Guid taskId)
    {
        if (Current.Tasks.All(task => task.Id != taskId))
            return;
        Replace(Current with { Tasks = Current.Tasks.Where(task => task.Id != taskId).ToList() });
    }

    /// <summary>Titles of the newest situations (by creation time) for this topic key and level.</summary>
    public IReadOnlyList<string> RecentTitles(string topicKey, WritingLevel level, int count = 10) =>
        Current.Tasks
            .Where(task => task.Level == level && string.Equals(task.TopicKey, topicKey, StringComparison.Ordinal))
            .OrderByDescending(task => task.CreatedAt)
            .Take(count)
            .Select(task => task.Title)
            .ToList();

    /// <summary>
    /// Saved situations grouped by topic. <paramref name="level"/> keeps only that level when set; when
    /// <paramref name="onlyNotPassed"/> is true, passed situations are left out. Groups, and the situations inside
    /// them, are ordered by newest activity (latest attempt time, else creation time) descending.
    /// </summary>
    public IReadOnlyList<PteTopicGroup> Grouped(WritingLevel? level, bool onlyNotPassed)
    {
        return Current.Tasks
            .Where(task => level is null || task.Level == level.Value)
            .Where(task => !onlyNotPassed || !PteTaskRules.IsPassed(task))
            .GroupBy(task => task.TopicKey, StringComparer.Ordinal)
            .Select(group =>
            {
                var tasks = group.OrderByDescending(LatestActivity).ToList();
                return new PteTopicGroup(group.Key, tasks[0].TopicName, tasks);
            })
            .OrderByDescending(group => group.Tasks.Max(LatestActivity))
            .ToList();
    }

    private static DateTimeOffset LatestActivity(PteTask task) =>
        task.Attempts.Count == 0 ? task.CreatedAt : task.Attempts.Max(attempt => attempt.At);

    private void Replace(PteWritingBook updated)
    {
        Current = PteTaskRules.Trim(updated);
        _store.Save(Current);
        Changed?.Invoke();
    }
}
