using PteFloatingSentence.Core.Pte;

namespace PteFloatingSentence.Windows;

public sealed class FoundationSession
{
    public static IReadOnlyList<string> Modes { get; } = ["main", "keywords", "notes", "paraphrase", "combine"];

    private readonly Passage passage;
    private readonly Dictionary<string, Attempt> latest = [];

    public FoundationSession(Passage passage, IEnumerable<Attempt>? history = null)
    {
        this.passage = passage;
        foreach (var attempt in history ?? [])
            Remember(attempt);
    }

    public string ResumeMode => latest.Values
        .Where(a => a.SubmittedUtc is null)
        .MaxBy(a => a.UpdatedUtc ?? a.StartedUtc)?.Mode
        ?? Modes.FirstOrDefault(mode => !latest.ContainsKey(mode))
        ?? Modes[^1];

    public string Next(string mode)
    {
        ValidateMode(mode);
        return Modes.SkipWhile(m => m != mode).Skip(1).FirstOrDefault() ?? Modes[^1];
    }

    public string BuildDraft() => Latest("combine")?.Answer ?? "";

    public Attempt? Latest(string mode) => latest.GetValueOrDefault(mode);

    public Attempt Draft(string mode) => Latest(mode) ?? NewAttempt(mode, null);

    public Attempt Retry(string mode) => NewAttempt(mode, Latest(mode)?.Id);

    public void Remember(Attempt attempt)
    {
        if (attempt.PassageId != passage.Id || attempt.Revision != passage.Revision || !Modes.Contains(attempt.Mode))
            return;

        var previous = Latest(attempt.Mode);
        if (previous is null || attempt.StartedUtc >= previous.StartedUtc)
            latest[attempt.Mode] = attempt;
    }

    public string[] IdeaOrder()
    {
        var source = passage.Ideas.Select(i => i.SentenceId).Distinct().ToArray();
        var labels = Latest("main")?.SelectedIds ?? [];
        var chosen = source.Where(id => labels.Contains($"{id}:Main") || labels.Contains($"{id}:Support")).ToArray();
        return chosen.Length >= 2 ? chosen : source;
    }

    private Attempt NewAttempt(string mode, Guid? retryOf)
    {
        ValidateMode(mode);
        return new(Guid.NewGuid(), passage.Id, passage.Revision, mode, DateTimeOffset.UtcNow,
            null, "", [], "", retryOf, false);
    }

    private static void ValidateMode(string mode)
    {
        if (!Modes.Contains(mode))
            throw new ArgumentOutOfRangeException(nameof(mode));
    }
}
