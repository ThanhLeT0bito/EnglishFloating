using PteFloatingSentence.Core;

namespace PteFloatingSentence.Windows;

/// <summary>
/// WPF-free text and colour choices for the PTE Writing page: the live word counter and its colour, the countdown
/// timer, the criterion labels, the score trend, the tip button and a tense-guide line. Each helper is tiny and tested;
/// the page turns the colours into brushes and the strings into controls.
/// </summary>
public static class PteWritingPresentation
{
    /// <summary>
    /// The topic for the next situation: a random one of the selected topics, or of all built-in topics when none
    /// is selected (as on the Writing page). With more than one to choose from, the topic used last time is skipped.
    /// </summary>
    public static WritingTopic NextTopic(AppSettings settings, string? lastTopicKey, Random random)
    {
        ArgumentNullException.ThrowIfNull(random);
        var selected = WritingTopicRules.SelectedTopics(settings);
        IReadOnlyList<WritingTopic> pool = selected.Count > 0 ? selected : WritingTopics.BuiltIn;
        if (pool.Count > 1 && lastTopicKey is not null)
            pool = pool.Where(topic => topic.Key != lastTopicKey).ToList();
        return pool[random.Next(pool.Count)];
    }

    /// <summary>The live word counter, e.g. "62 / 40–80 words".</summary>
    public static string CounterText(int words, WritingLevel level)
    {
        var format = PteTaskRules.Format(level);
        return $"{words} / {format.MinWords}–{format.MaxWords} words";
    }

    /// <summary>ARGB hex colour of the word counter: grey below the range, green inside it, red above it.</summary>
    public static string RangeColor(PteRangeState state) => state switch
    {
        PteRangeState.Inside => "#FF34D399",
        PteRangeState.Above => "#FFF87171",
        _ => "#FF94A3B8"
    };

    /// <summary>The countdown as "mm:ss" while time is left, then "Time's up" at or below zero.</summary>
    public static string TimerText(int secondsRemaining)
    {
        if (secondsRemaining <= 0)
            return "Time's up";
        return $"{secondsRemaining / 60:00}:{secondsRemaining % 60:00}";
    }

    /// <summary>The short English label of a scored criterion.</summary>
    public static string CriterionLabel(PteCriterion criterion) => criterion switch
    {
        PteCriterion.GrammarTense => "Grammar & tense",
        PteCriterion.Grammar => "Grammar",
        PteCriterion.Vocabulary => "Vocabulary",
        PteCriterion.Spelling => "Spelling",
        PteCriterion.CoversPoints => "Covers the points",
        PteCriterion.FormatTone => "Format & tone",
        PteCriterion.Content => "Content",
        PteCriterion.StructureCoherence => "Structure & coherence",
        PteCriterion.VocabularyRange => "Vocabulary range",
        _ => criterion.ToString()
    };

    /// <summary>The score trend of a situation, e.g. "55 → 72 → 85" (delegates to <see cref="PteTaskRules.TrendText"/>).</summary>
    public static string TrendText(PteTask task) => PteTaskRules.TrendText(task);

    /// <summary>The tip button's label, e.g. "Tip 2/3"; the shown number never passes the total.</summary>
    public static string TipButtonText(int revealed, int total) => $"Tip {Math.Clamp(revealed, 0, total)}/{total}";

    /// <summary>One tense-guide line, e.g. "Sentences 1–2: tells what happened → Past simple ✓".</summary>
    public static string TensePartLine(PteTensePart part) =>
        $"{SentenceLabel(part.SentenceRange)} {part.SentenceRange}: {part.Reason} → {part.Tense} {(part.UsedCorrectly ? "✓" : "✗")}";

    // "Sentence 4" for one sentence, "Sentences 1–2" for a range or a list.
    private static string SentenceLabel(string range) => range.All(char.IsDigit) ? "Sentence" : "Sentences";

    /// <summary>
    /// The review of one attempt as display text, shared by the Viết tab and the "Bài đã làm" attempt expander:
    /// the practice score with the overall comment (plus the cap warning when the text is outside the form band),
    /// one line per criterion of the level, the tense guide, each sentence with its correction and explanations,
    /// and the model answer.
    /// </summary>
    public static PteReviewView ReviewView(WritingLevel level, PteAttempt attempt)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        var review = attempt.Review ?? PteReview.Empty;
        var format = PteTaskRules.Format(level);
        var score = $"Practice score {attempt.OverallScore}/100 · {review.OverallComment}";
        if (PteTaskRules.IsOutsideForm(attempt.WordCount, level))
            score += $"\nScore capped at {PteTaskRules.FormCap}: write {format.FormMinWords}–{format.FormMaxWords} words";
        var criteria = format.Criteria.Select(item =>
        {
            var found = review.CriterionScores.FirstOrDefault(x => x.Criterion == item.Criterion);
            var value = review.NotReviewed.Contains(item.Criterion) ? "not reviewed" : found?.Score.ToString() ?? "not reviewed";
            return $"{CriterionLabel(item.Criterion)}: {value}";
        }).ToList();
        var tenses = review.TenseParts.Select(TensePartLine).ToList();
        var sentences = review.SentenceReviews
            .Select(sentence => $"{sentence.Sentence}\n→ {sentence.Corrected}"
                + (sentence.Issues.Count == 0 ? string.Empty : "\n" + string.Join("; ", sentence.Issues.Select(issue => issue.Explanation))))
            .ToList();
        return new PteReviewView(score, criteria, tenses, sentences, review.ModelAnswer);
    }

    /// <summary>
    /// The attempts of a situation for the "Bài đã làm" list: newest first, numbered in the order they were written
    /// (the first attempt is "Attempt 1"), each with its text and review.
    /// </summary>
    public static IReadOnlyList<PteAttemptRow> AttemptRows(PteTask task)
    {
        ArgumentNullException.ThrowIfNull(task);
        return task.Attempts
            .OrderBy(attempt => attempt.At)
            .Select((attempt, i) => new PteAttemptRow(
                $"Attempt {i + 1} · {attempt.At:g} · {attempt.WordCount} words · {attempt.OverallScore}/100",
                attempt.Text,
                ReviewView(task.Level, attempt)))
            .Reverse()
            .ToList();
    }

    /// <summary>The first <paramref name="count"/> tip tiers that have content, in reveal order.</summary>
    public static IReadOnlyList<string> RevealedTips(WritingTips tips, int count) =>
        WritingTipRules.AvailableTiers(tips)
            .Take(Math.Max(0, count))
            .Select(tier => tier switch
            {
                WritingTipTier.Vocabulary => "Vocabulary: " + string.Join(", ", tips.Vocabulary.Select(item => $"{item.English} — {item.Vietnamese}")),
                WritingTipTier.Grammar => "Guide: " + tips.Grammar,
                _ => "Starter: " + tips.Starter
            })
            .ToList();

    /// <summary>"Repeated: Past simple, Articles" for mistakes repeated in the last two attempts; empty when none.</summary>
    public static string RepeatedText(PteTask task)
    {
        var repeated = PteTaskRules.RepeatedMistakes(task);
        return repeated.Count == 0 ? string.Empty : "Repeated: " + string.Join(", ", repeated);
    }
}

/// <summary>One attempt's review as display text (see <see cref="PteWritingPresentation.ReviewView"/>).</summary>
public sealed record PteReviewView(
    string Score,
    IReadOnlyList<string> Criteria,
    IReadOnlyList<string> TenseLines,
    IReadOnlyList<string> Sentences,
    string ModelAnswer);

/// <summary>One row of the "Bài đã làm" attempt list: its header, the text and the review.</summary>
public sealed record PteAttemptRow(string Label, string Text, PteReviewView Review);
