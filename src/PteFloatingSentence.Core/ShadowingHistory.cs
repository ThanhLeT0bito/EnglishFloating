using System.Text.Json;
using System.Text.RegularExpressions;

namespace PteFloatingSentence.Core;

public sealed record ShadowingScore(Guid Id, string Reference, DateTimeOffset At, double Overall, double Accuracy,
    double Fluency, double Completeness);

public sealed record WeakWord(string Word, int Count, DateTimeOffset LastAt);

public sealed class ShadowingHistory(string? path = null)
{
    private sealed record Entry(ShadowingScore Score, string[] Words);
    private const int Limit = 100;
    private static readonly Regex Token = new(@"[\p{L}\p{N}]+(?:['’-][\p{L}\p{N}]+)*");
    private static readonly JsonSerializerOptions Options = new()
    {
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true
    };
    private Entry[] _memory = [];

    public IReadOnlyList<ShadowingScore> Scores => Read().Select(entry => entry.Score).ToArray();

    public IReadOnlyList<WeakWord> WeakWords => Read()
        .SelectMany(entry => entry.Words.Select(word => (Word: word, entry.Score.At)))
        .GroupBy(item => item.Word)
        .Select(group => new WeakWord(group.Key, group.Count(), group.Max(item => item.At)))
        .OrderByDescending(word => word.Count)
        .ThenByDescending(word => word.LastAt)
        .ThenBy(word => word.Word, StringComparer.Ordinal)
        .ToArray();

    public void Save(Guid id, string reference, PronunciationReport report, DateTimeOffset at)
    {
        var score = new ShadowingScore(id, reference, at.ToUniversalTime(), report.Overall, report.Accuracy,
            report.Fluency, report.Completeness);
        if (!ValidScore(score))
            throw new JsonException("Invalid shadowing score.");

        var missed = report.Words
            .Where(word => word.ErrorType is not ("Omission" or "Insertion")
                && (word.ErrorType == "Mispronunciation" || word.Accuracy < 70))
            .Select(word => Normalize(Token.Match(word.Word).Value));

        // Only retain words drawn from the reference, never the recognized transcript.
        var entry = new Entry(score, ReferenceWords(reference).Intersect(missed).ToArray());
        var entries = Read().Where(item => item.Score.Id != id).Prepend(entry)
            .OrderByDescending(item => item.Score.At).Take(Limit).ToArray();
        if (path is null)
        {
            _memory = entries;
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllBytes(temporary, JsonSerializer.SerializeToUtf8Bytes(entries));
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    public void Clear()
    {
        if (path is null)
            _memory = [];
        else
            File.Delete(path);
    }

    private static string Normalize(string word) => word.ToLowerInvariant().Replace('’', '\'');
    private static IEnumerable<string> ReferenceWords(string text) =>
        Token.Matches(text).Select(match => Normalize(match.Value));

    private static bool ValidScore(ShadowingScore score) =>
        !string.IsNullOrWhiteSpace(score.Reference) &&
        score.Overall is >= 0 and <= 100 && score.Accuracy is >= 0 and <= 100 &&
        score.Fluency is >= 0 and <= 100 && score.Completeness is >= 0 and <= 100;

    private Entry[] Read()
    {
        if (path is null)
            return _memory;

        Entry[]? entries;
        try
        {
            entries = JsonSerializer.Deserialize<Entry[]>(File.ReadAllBytes(path), Options);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return [];
        }

        if (entries is null || entries.Length > Limit || entries.Any(entry =>
                entry is null || !ValidScore(entry.Score) ||
                entry.Words.Intersect(ReferenceWords(entry.Score.Reference)).Count() != entry.Words.Length) ||
            entries.DistinctBy(entry => entry.Score.Id).Count() != entries.Length)
            throw new JsonException("Invalid shadowing history.");

        return entries.OrderByDescending(entry => entry.Score.At).ToArray();
    }
}
