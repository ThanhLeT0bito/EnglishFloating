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
        PteCriterion.Form => "Form",
        PteCriterion.GeneralLinguisticRange => "Linguistic range",
        _ => criterion.ToString()
    };

    /// <summary>The score trend of a situation, e.g. "55 → 72 → 85" (delegates to <see cref="PteTaskRules.TrendText"/>).</summary>
    public static string TrendText(PteTask task) => PteTaskRules.TrendText(task);

    /// <summary>The tip button's label, e.g. "Tip 2/3"; the shown number never passes the total.</summary>
    public static string TipButtonText(int revealed, int total) => $"Tip {Math.Clamp(revealed, 0, total)}/{total}";

    /// <summary>
    /// One tense-guide row, e.g. "Sentences 1–2 · Past simple · reason", with "you used Present simple" when the
    /// tense was wrong and the AI named the one used.
    /// </summary>
    public static PteTenseRow TenseRow(PteTensePart part)
    {
        ArgumentNullException.ThrowIfNull(part);
        var text = $"{SentenceLabel(part.SentenceRange)} {part.SentenceRange} · {part.Tense}";
        if (part.Reason.Length > 0)
            text += $" · {part.Reason}";
        var used = !part.UsedCorrectly && part.Used.Length > 0 ? $"you used {part.Used}" : string.Empty;
        return new PteTenseRow(part.UsedCorrectly, text, used);
    }

    /// <summary>ARGB hex colour of a plan step's learner side: green good, amber needs work, red missing.</summary>
    public static string PlanStatusColor(PtePlanStatus status) => status switch
    {
        PtePlanStatus.Good => "#FF4ADE80",
        PtePlanStatus.Missing => "#FFF87171",
        _ => "#FFFBBF24"
    };

    // "Sentence 4" for one sentence, "Sentences 1–2" for a range or a list.
    private static string SentenceLabel(string range) => range.All(char.IsDigit) ? "Sentence" : "Sentences";

    /// <summary>
    /// The review of one attempt for the shared review renderer (Write tab and History attempt expander), in the
    /// order it is shown: score header (score, comment, criteria, cap warning), mistakes grouped by type, the
    /// learner's sentences with their mistakes highlighted, the tense guide, the plan against the learner's order,
    /// the improved text and the model answer. Lists and strings are empty when the review has no data for them.
    /// </summary>
    public static PteReviewView ReviewView(WritingLevel level, PteAttempt attempt)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        var review = attempt.Review ?? PteReview.Empty;
        var format = PteTaskRules.Format(level);
        var form = attempt.CriterionScores.FirstOrDefault(score => score.Criterion == PteCriterion.Form);
        // Essays saved before Form was a criterion keep the score, criteria and warning they were given then.
        var scoredEssay = level == WritingLevel.Hard && form is not null;
        var capWarning = scoredEssay ? EssayWarning(attempt, form!.Score, format)
            : PteTaskRules.IsOutsideForm(attempt.WordCount, level)
                ? $"Score capped at {PteTaskRules.FormCap}: write {format.FormMinWords}–{format.FormMaxWords} words"
                : string.Empty;
        var shown = level == WritingLevel.Hard && !scoredEssay
            ? format.Criteria.Where(item => item.Criterion is not (PteCriterion.Form or PteCriterion.GeneralLinguisticRange))
            : format.Criteria;
        var criteria = shown.Select(item =>
        {
            var found = item.Criterion == PteCriterion.Form ? form : review.CriterionScores.FirstOrDefault(x => x.Criterion == item.Criterion);
            var value = review.NotReviewed.Contains(item.Criterion) ? "not reviewed" : found?.Score.ToString() ?? "not reviewed";
            return new PteCriterionChip(CriterionLabel(item.Criterion), value);
        }).ToList();
        var (groups, count) = MistakeGroups(review.SentenceReviews);
        return new PteReviewView(
            $"Practice score {attempt.OverallScore}/100",
            review.OverallComment,
            criteria,
            capWarning,
            count == 0 && groups.Count == 0 ? string.Empty : $"Mistakes to fix ({count})",
            groups,
            review.SentenceReviews.Select((sentence, i) => SentenceView(i + 1, sentence)).ToList(),
            review.TenseParts.Select(TenseRow).ToList(),
            review.StructureComment,
            review.Plan.Select((step, i) => PlanRow(i + 1, step)).ToList(),
            review.ImprovedText,
            review.ModelAnswer);
    }

    /// <summary>Why an essay scored 0 or lost Form points; empty when neither happened.</summary>
    private static string EssayWarning(PteAttempt attempt, int form, PteTaskFormat format)
    {
        var target = $"{format.MinWords}–{format.MaxWords} words";
        if (PteTaskRules.EssayFormScore(attempt.WordCount) == 0)
            return $"Score 0: an essay needs {PteTaskRules.EssayMinScoredWords}–{PteTaskRules.EssayMaxScoredWords} words. Aim for {target}";
        if (form == 0)
            return "Score 0: use normal capital letters and punctuation";
        if (attempt.CriterionScores.Any(score => score.Criterion == PteCriterion.Content && score.Score == 0))
            return "Score 0: the essay does not answer the question";
        return form < 100 ? $"Form 1/2: write {target} for full points" : string.Empty;
    }

    // Teaching order of the mistake groups: tense and grammar first, punctuation last (muted, never scored).
    private static (int Order, string Label) MistakeGroup(WritingIssueType type) => type switch
    {
        WritingIssueType.WordOrder => (1, "Word order"),
        WritingIssueType.Vocabulary => (2, "Vocabulary"),
        WritingIssueType.Spelling => (3, "Spelling"),
        WritingIssueType.MissingMeaning or WritingIssueType.ExtraMeaning => (4, "Missing or extra meaning"),
        WritingIssueType.Punctuation => (5, "Punctuation (does not lower the score)"),
        _ => (0, "Tense & grammar")
    };

    /// <summary>
    /// Every issue of every sentence, grouped in teaching order; inside a group tense issues come first, then by
    /// sentence number, then in the AI's order. The count leaves out punctuation.
    /// </summary>
    private static (List<PteMistakeGroup> Groups, int Count) MistakeGroups(IReadOnlyList<PteSentenceReview> sentences)
    {
        var all = sentences
            .SelectMany((sentence, i) => sentence.Issues.Select(issue => (Issue: issue, Number: i + 1)))
            .ToList();
        var groups = all
            .GroupBy(item => MistakeGroup(item.Issue.Type))
            .OrderBy(group => group.Key.Order)
            .Select(group => new PteMistakeGroup(
                group.Key.Label,
                group.Key.Order == 5,
                group
                    .OrderBy(item => item.Issue.Tag == WritingSkillTag.Tense ? 0 : 1)
                    .ThenBy(item => item.Number)
                    .Select(item => new PteMistakeRow(item.Issue.Original, item.Issue.Suggestion, item.Issue.Explanation, $"Sentence {item.Number}"))
                    .ToList()))
            .ToList();
        return (groups, all.Count(item => item.Issue.Type != WritingIssueType.Punctuation));
    }

    /// <summary>A sentence split into plain and mistake segments (as the Writing page highlights its answer).</summary>
    private static PteSentenceView SentenceView(int number, PteSentenceReview sentence)
    {
        var highlights = WritingFeedbackRules.MapHighlights(sentence.Sentence, sentence.Issues);
        var segments = WritingPresentation.SplitAnswer(sentence.Sentence, highlights)
            .Select(segment =>
            {
                if (segment.IssueIndex is not int index)
                    return new PteSentenceSegment(segment.Text, false, false, string.Empty);
                var issue = sentence.Issues[index];
                return new PteSentenceSegment(
                    segment.Text,
                    true,
                    issue.Type == WritingIssueType.Punctuation,
                    $"{WritingPresentation.IssueLabel(issue.Type)}: {WritingPresentation.IssueText(issue)}");
            })
            .ToList();
        var changed = sentence.Corrected.Length > 0 && !string.Equals(sentence.Corrected, sentence.Sentence, StringComparison.Ordinal);
        return new PteSentenceView(number, segments, changed ? sentence.Corrected : string.Empty, !changed && sentence.Issues.Count == 0);
    }

    /// <summary>A plan step with the learner's side: "your sentence 2 · good", "needs work: note" or "missing: note".</summary>
    private static PtePlanRow PlanRow(int number, PtePlanStep step)
    {
        var where = step.LearnerSentences.Length > 0 && step.Status != PtePlanStatus.Missing
            ? $"your {SentenceLabel(step.LearnerSentences).ToLowerInvariant()} {step.LearnerSentences} · "
            : string.Empty;
        var status = step.Status switch
        {
            PtePlanStatus.Good => "good",
            PtePlanStatus.Missing => "missing",
            _ => "needs work"
        };
        var note = step.Status != PtePlanStatus.Good && step.Note.Length > 0 ? $": {step.Note}" : string.Empty;
        return new PtePlanRow(number, step.Step, step.Says, step.Tense, step.Example, step.Status, where + status + note);
    }

    /// <summary>
    /// The attempts of a situation for the History list: newest first, numbered in the order they were written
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

/// <summary>One attempt's review laid out for the shared renderer (see <see cref="PteWritingPresentation.ReviewView"/>).</summary>
/// <param name="Score">"Practice score 64/100".</param>
/// <param name="Comment">The overall comment, shown on its own line; may be empty.</param>
/// <param name="Criteria">One labelled score per criterion of the level.</param>
/// <param name="CapWarning">The form-band warning, or empty inside the band.</param>
/// <param name="MistakesHeader">"Mistakes to fix (n)", or empty when there are no issues at all.</param>
/// <param name="MistakeGroups">Issues grouped in teaching order, punctuation last and muted.</param>
/// <param name="Sentences">Each sentence with its mistakes highlighted.</param>
/// <param name="Tenses">The tense guide.</param>
/// <param name="StructureComment">The comment on the learner's order of ideas; may be empty.</param>
/// <param name="Plan">The plan steps with the learner's side.</param>
/// <param name="ImprovedText">The learner's text corrected and reorganized; may be empty.</param>
/// <param name="ModelAnswer">The model answer; may be empty.</param>
public sealed record PteReviewView(
    string Score,
    string Comment,
    IReadOnlyList<PteCriterionChip> Criteria,
    string CapWarning,
    string MistakesHeader,
    IReadOnlyList<PteMistakeGroup> MistakeGroups,
    IReadOnlyList<PteSentenceView> Sentences,
    IReadOnlyList<PteTenseRow> Tenses,
    string StructureComment,
    IReadOnlyList<PtePlanRow> Plan,
    string ImprovedText,
    string ModelAnswer);

/// <summary>A criterion's short label and its score or "not reviewed".</summary>
public sealed record PteCriterionChip(string Label, string Value);

/// <summary>One group of mistakes ("Tense &amp; grammar", ...); <see cref="Muted"/> for punctuation.</summary>
public sealed record PteMistakeGroup(string Label, bool Muted, IReadOnlyList<PteMistakeRow> Items);

/// <summary>One mistake: the original text (empty when something is missing), the fix, why, and "Sentence n".</summary>
public sealed record PteMistakeRow(string Original, string Suggestion, string Explanation, string SentenceLabel);

/// <summary>One learner sentence: its number, its text in segments, the correction when different, and whether it was correct.</summary>
public sealed record PteSentenceView(int Number, IReadOnlyList<PteSentenceSegment> Segments, string Corrected, bool IsCorrect);

/// <summary>A piece of a sentence; a mistake carries a tooltip, and punctuation mistakes are muted.</summary>
public sealed record PteSentenceSegment(string Text, bool IsMistake, bool Muted, string Tooltip);

/// <summary>A tense-guide row: whether the tense was right, "Sentences 1–2 · Past simple · reason", and "you used ..." or empty.</summary>
public sealed record PteTenseRow(bool Ok, string Text, string Used);

/// <summary>A plan step and the learner's side of it (coloured by <see cref="Status"/>).</summary>
public sealed record PtePlanRow(int Number, string Step, string Says, string Tense, string Example, PtePlanStatus Status, string LearnerText);

/// <summary>One row of the History attempt list: its header, the text and the review.</summary>
public sealed record PteAttemptRow(string Label, string Text, PteReviewView Review);
