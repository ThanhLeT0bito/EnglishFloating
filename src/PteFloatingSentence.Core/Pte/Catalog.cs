namespace PteFloatingSentence.Core.Pte;

public enum Role { Main, Support, Example }
public record Sentence(string Id, string Text, Role Role);
public record Idea(string Id, string SentenceId, string Meaning, string[] Aliases);
public record Passage(string Id, int Revision, string Topic, string Level, string Title,
    Sentence[] Sentences, Idea[] Ideas, string[] Collocations, string ModelAnswer)
{
    public string Text => string.Join(" ", Sentences.Select(s => s.Text));
    public int WordCount => Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
}

public record Attempt(Guid Id, string PassageId, int Revision, string Mode,
    DateTimeOffset StartedUtc, DateTimeOffset? SubmittedUtc, string Answer,
    string[] SelectedIds, string Notes, Guid? RetryOf, bool TimedOut)
{
    public DateTimeOffset? UpdatedUtc { get; init; }
    public string Connector { get; init; } = "";
    public string[] SelfChecks { get; init; } = [];
}

public static class Catalog
{
    public static IReadOnlyList<Passage> Seeds { get; } = SeedPassages.All;

    public static string[] Validate(Passage p)
    {
        static bool Invalid(string[]? values) => values is not { Length: > 0 } || values.Any(string.IsNullOrWhiteSpace);
        if (Invalid([p.Id,p.Topic,p.Title,p.ModelAnswer]) || p.Revision < 1 ||
            p.Level is not ("B1" or "B2" or "C1") || Invalid(p.Collocations))
            return ["Missing passage details or invalid level."];
        if (p.Sentences is not { Length: > 0 } || p.Sentences.Any(s =>
            s is null || Invalid([s.Id,s.Text]) || !Enum.IsDefined(s.Role)) ||
            p.Sentences.Select(s => s.Id).Distinct().Count() != p.Sentences.Length ||
            !p.Sentences.Any(s => s.Role == Role.Main) || p.WordCount > 300)
            return ["Check sentence IDs, main idea and 300-word limit."];
        if (p.Ideas is not { Length: > 0 } || p.Ideas.Any(i => i is null ||
            Invalid([i.Id,i.Meaning]) || Invalid(i.Aliases) ||
            !p.Sentences.Any(s => s.Id == i.SentenceId && s.Role != Role.Example)) ||
            p.Ideas.Select(i => i.Id).Distinct().Count() != p.Ideas.Length ||
            !p.Sentences.Any(s => s.Role == Role.Main && p.Ideas.Any(i => i.SentenceId == s.Id)))
            return ["Check idea IDs, aliases and source sentences."];
        return [];
    }
}
