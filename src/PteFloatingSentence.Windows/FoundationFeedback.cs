using PteFloatingSentence.Core.Pte;

namespace PteFloatingSentence.Windows;

internal static class FoundationFeedback
{
    public static Sentence MainIdea(Passage passage) => passage.Sentences.First(s =>
        s.Role == Role.Main && passage.Ideas.Any(i => i.SentenceId == s.Id));

    public static string Describe(Passage passage, Attempt attempt)
    {
        if (attempt.Mode == "main")
        {
            var chosen = passage.Sentences.Where(s => attempt.SelectedIds.Contains($"{s.Id}:Main")
                || attempt.SelectedIds.Contains($"{s.Id}:Support")).Select(s => s.Id).ToArray();
            var missing = FoundationRules.Missing(passage, chosen);
            var corrections = passage.Sentences.Where(s => !attempt.SelectedIds.Contains($"{s.Id}:{s.Role}"))
                .Select(s => $"{s.Id} → {s.Role}").ToArray();
            return $"Labels matched: {passage.Sentences.Length - corrections.Length}/{passage.Sentences.Length}"
                + (missing.Length > 0 ? $"\nMissing ideas: {string.Join(", ", missing)}" : "")
                + (corrections.Length > 0 ? $"\nReview labels: {string.Join("  ·  ", corrections)}" : "");
        }

        var ideas = passage.Ideas.Where(i => attempt.Mode != "paraphrase" ||
            i.SentenceId == MainIdea(passage).Id).ToArray();
        string text = attempt.Mode == "notes" ? attempt.Notes : attempt.Answer;
        var hits = ideas.Where(i => FoundationRules.Match(i, text)).ToHashSet();
        var details = ideas.Select(i => $"{(hits.Contains(i) ? "✓" : "–")} {i.SentenceId}  {string.Join(" / ", i.Aliases)}  ·  {i.Meaning}");
        var result = $"Keyword matches: {hits.Count}/{ideas.Length} ideas. Other wording can be valid."
            + "\n" + string.Join("\n", details);
        if (attempt.Mode == "keywords") return result;
        return result + "\n\nSample summary of the full passage\n" + passage.ModelAnswer;
    }
}
