namespace PteFloatingSentence.Core;

/// <summary>Where a word count sits against a level's target range, for the live counter's colour.</summary>
public enum PteRangeState
{
    /// <summary>Fewer words than the target range (grey).</summary>
    Below = 0,

    /// <summary>Inside the target range (green).</summary>
    Inside = 1,

    /// <summary>More words than the target range (red).</summary>
    Above = 2
}

/// <summary>
/// The rules of one PTE Writing task: its name, target word range (for the counter), no-penalty form band
/// (for the score cap), suggested minutes and criteria weights.
/// </summary>
public sealed record PteTaskFormat(
    WritingLevel Level,
    string Name,
    int MinWords,
    int MaxWords,
    int FormMinWords,
    int FormMaxWords,
    int Minutes,
    IReadOnlyList<(PteCriterion Criterion, int Weight)> Criteria);

/// <summary>
/// Task rules per level: word ranges, suggested times and criteria weights; the word counter; the overall score
/// with the form cap; passed/trend/repeated-mistake helpers; and the saved-book limits and trimming.
/// </summary>
public static class PteTaskRules
{
    /// <summary>The Easy and Email overall score is capped at this when the word count is outside the form band.</summary>
    public const int FormCap = 50;

    /// <summary>An essay with fewer words than this gets no Form points, so it scores 0.</summary>
    public const int EssayMinScoredWords = 120;

    /// <summary>An essay with more words than this gets no Form points, so it scores 0.</summary>
    public const int EssayMaxScoredWords = 380;

    /// <summary>A situation is passed when its best score is at least this.</summary>
    public const int PassScore = 75;

    /// <summary>Newest attempts kept per situation.</summary>
    public const int MaxAttemptsPerTask = 20;

    /// <summary>Situations kept; those without a newer attempt are dropped first.</summary>
    public const int MaxTasks = 300;

    /// <summary>Characters kept per attempt's text.</summary>
    public const int MaxTextLength = 4000;

    private static readonly PteTaskFormat EasyFormat = new(
        WritingLevel.Easy, "Short paragraph", 40, 80, 40, 80, 10,
        [
            (PteCriterion.GrammarTense, 50),
            (PteCriterion.Vocabulary, 20),
            (PteCriterion.Spelling, 15),
            (PteCriterion.CoversPoints, 15)
        ]);

    private static readonly PteTaskFormat EmailFormat = new(
        WritingLevel.Medium, "Write Email", 80, 120, 50, 120, 9,
        [
            (PteCriterion.CoversPoints, 25),
            (PteCriterion.FormatTone, 15),
            (PteCriterion.Grammar, 30),
            (PteCriterion.Vocabulary, 15),
            (PteCriterion.Spelling, 15)
        ]);

    // The weights are the maximum points of each trait in Pearson's PTE Academic score guide (26 in total).
    private static readonly PteTaskFormat EssayFormat = new(
        WritingLevel.Hard, "Write Essay", 200, 300, 200, 300, 20,
        [
            (PteCriterion.Content, 6),
            (PteCriterion.Form, 2),
            (PteCriterion.StructureCoherence, 6),
            (PteCriterion.Grammar, 2),
            (PteCriterion.GeneralLinguisticRange, 6),
            (PteCriterion.VocabularyRange, 2),
            (PteCriterion.Spelling, 2)
        ]);

    /// <summary>The task rules for a level.</summary>
    public static PteTaskFormat Format(WritingLevel level) => level switch
    {
        WritingLevel.Medium => EmailFormat,
        WritingLevel.Hard => EssayFormat,
        _ => EasyFormat
    };

    /// <summary>
    /// Counts words as runs of letters and digits; an apostrophe (straight or curly) or hyphen inside a run keeps it
    /// one word, so "don't", "don’t", "well-known" and "2025" each count as one.
    /// </summary>
    public static int CountWords(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return 0;

        var count = 0;
        var inWord = false;
        foreach (var ch in text)
        {
            if (char.IsLetterOrDigit(ch))
            {
                if (!inWord)
                {
                    count++;
                    inWord = true;
                }
            }
            else if (!(inWord && IsWordJoiner(ch)))
            {
                inWord = false;
            }
        }

        return count;
    }

    private static bool IsWordJoiner(char ch) => ch is '\'' or '’' or '‘' or '-';

    /// <summary>Where a word count sits against the level's target range.</summary>
    public static PteRangeState RangeState(int words, WritingLevel level)
    {
        var format = Format(level);
        if (words < format.MinWords)
            return PteRangeState.Below;
        return words > format.MaxWords ? PteRangeState.Above : PteRangeState.Inside;
    }

    /// <summary>
    /// The weighted average of the level's criteria (a missing criterion counts 0), clamped to 0–100. Easy and Email
    /// are capped at <see cref="FormCap"/> when the word count is outside the form band. An essay is not capped: Form
    /// is one of its criteria, and it scores 0 when Content or Form is 0, as in Pearson's score guide.
    /// </summary>
    public static int OverallScore(IReadOnlyList<PteCriterionScore>? scores, int words, WritingLevel level)
    {
        var format = Format(level);
        var totalWeight = format.Criteria.Sum(criterion => criterion.Weight);
        if (totalWeight <= 0)
            return 0;

        var byCriterion = (scores ?? [])
            .GroupBy(score => score.Criterion)
            .ToDictionary(group => group.Key, group => group.Last().Score);

        if (level == WritingLevel.Hard)
        {
            byCriterion.TryAdd(PteCriterion.Form, EssayFormScore(words));
            if (byCriterion[PteCriterion.Form] <= 0 || byCriterion.GetValueOrDefault(PteCriterion.Content) <= 0)
                return 0;
        }

        double weighted = 0;
        foreach (var (criterion, weight) in format.Criteria)
        {
            var score = byCriterion.TryGetValue(criterion, out var value) ? Math.Clamp(value, 0, 100) : 0;
            weighted += (double)score * weight;
        }

        var result = (int)Math.Round(weighted / totalWeight, MidpointRounding.AwayFromZero);
        if (level != WritingLevel.Hard && IsOutsideForm(words, level))
            result = Math.Min(result, FormCap);
        return Math.Clamp(result, 0, 100);
    }

    /// <summary>The essay's Form score from its length: 100 for 200–300 words, 50 for 120–199 or 301–380, otherwise 0.</summary>
    public static int EssayFormScore(int words)
    {
        if (words is < EssayMinScoredWords or > EssayMaxScoredWords)
            return 0;
        return IsOutsideForm(words, WritingLevel.Hard) ? 50 : 100;
    }

    /// <summary>True when an essay is written only in capital letters or has no punctuation, which gives 0 for Form.</summary>
    public static bool HasUnscorableForm(string? text)
    {
        var value = text ?? string.Empty;
        var allCapitals = value.Any(char.IsUpper) && !value.Any(char.IsLower);
        return allCapitals || !value.Any(ch => ch is '.' or ',' or ';' or ':' or '!' or '?');
    }

    /// <summary>The AI's scores plus the Form score the app works out from the text. Only an essay has a Form criterion.</summary>
    public static IReadOnlyList<PteCriterionScore> WithForm(IReadOnlyList<PteCriterionScore> scores, string text, WritingLevel level)
    {
        ArgumentNullException.ThrowIfNull(scores);
        if (level != WritingLevel.Hard)
            return scores;

        var form = HasUnscorableForm(text) ? 0 : EssayFormScore(CountWords(text));
        return scores.Where(score => score.Criterion != PteCriterion.Form)
            .Append(new PteCriterionScore(PteCriterion.Form, form))
            .ToList();
    }

    /// <summary>
    /// True when <paramref name="words"/> is outside the level's full-credit form band. Easy and Email are then capped
    /// at <see cref="FormCap"/>; an essay loses Form points. The score and the page's warning both use this one rule.
    /// </summary>
    public static bool IsOutsideForm(int words, WritingLevel level)
    {
        var format = Format(level);
        return words < format.FormMinWords || words > format.FormMaxWords;
    }

    /// <summary>
    /// Makes a loaded book safe to use: drops null situations, attempts and list items, and turns null strings,
    /// lists, tips and reviews into their empty defaults (System.Text.Json writes an explicit JSON null over the
    /// initializers). Mirrors <see cref="WritingHistoryRules.Normalize"/>; call it before <see cref="Trim"/>.
    /// </summary>
    public static PteWritingBook Normalize(PteWritingBook? book)
    {
        if (book is null)
            return PteWritingBook.Empty;

        var tasks = (book.Tasks ?? [])
            .Where(task => task is not null)
            .Select(NormalizeTask)
            .ToList();
        return book with { Tasks = tasks };
    }

    private static PteTask NormalizeTask(PteTask task) => task with
    {
        TopicKey = task.TopicKey ?? string.Empty,
        TopicName = task.TopicName ?? string.Empty,
        Title = task.Title ?? string.Empty,
        Situation = task.Situation ?? string.Empty,
        VietnameseTranslation = task.VietnameseTranslation ?? string.Empty,
        TranslationLanguage = MeaningLanguages.NormalizeNative(task.TranslationLanguage),
        ModelAnswer = task.ModelAnswer ?? string.Empty,
        Points = (task.Points ?? []).Where(point => point is not null).ToList(),
        Tips = NormalizeTips(task.Tips),
        Attempts = (task.Attempts ?? [])
            .Where(attempt => attempt is not null)
            .Select(NormalizeAttempt)
            .ToList()
    };

    private static WritingTips NormalizeTips(WritingTips? tips)
    {
        if (tips is null)
            return WritingTips.Empty;

        var vocabulary = (tips.Vocabulary ?? [])
            .Where(item => item is not null)
            .Select(item => item with
            {
                Vietnamese = item.Vietnamese ?? string.Empty,
                English = item.English ?? string.Empty,
                PartOfSpeech = item.PartOfSpeech ?? string.Empty
            })
            .ToList();
        return new WritingTips(vocabulary, tips.Grammar ?? string.Empty, tips.Starter ?? string.Empty);
    }

    private static PteAttempt NormalizeAttempt(PteAttempt attempt) => attempt with
    {
        Text = attempt.Text ?? string.Empty,
        CriterionScores = (attempt.CriterionScores ?? []).Where(score => score is not null).ToList(),
        Review = NormalizeReview(attempt.Review)
    };

    private static PteReview NormalizeReview(PteReview? review)
    {
        if (review is null)
            return PteReview.Empty;

        return review with
        {
            OverallComment = review.OverallComment ?? string.Empty,
            ModelAnswer = review.ModelAnswer ?? string.Empty,
            StructureComment = review.StructureComment ?? string.Empty,
            ImprovedText = review.ImprovedText ?? string.Empty,
            Plan = (review.Plan ?? [])
                .Where(step => step is not null)
                .Select(step => step with
                {
                    Step = step.Step ?? string.Empty,
                    Says = step.Says ?? string.Empty,
                    Tense = step.Tense ?? string.Empty,
                    Example = step.Example ?? string.Empty,
                    LearnerSentences = step.LearnerSentences ?? string.Empty,
                    Note = step.Note ?? string.Empty
                })
                .ToList(),
            CriterionScores = (review.CriterionScores ?? []).Where(score => score is not null).ToList(),
            NotReviewed = review.NotReviewed ?? [],
            SentenceReviews = (review.SentenceReviews ?? [])
                .Where(sentence => sentence is not null)
                .Select(sentence => sentence with
                {
                    Sentence = sentence.Sentence ?? string.Empty,
                    Corrected = sentence.Corrected ?? string.Empty,
                    Issues = (sentence.Issues ?? [])
                        .Where(issue => issue is not null)
                        .Select(issue => issue with
                        {
                            Original = issue.Original ?? string.Empty,
                            Suggestion = issue.Suggestion ?? string.Empty,
                            Explanation = issue.Explanation ?? string.Empty
                        })
                        .ToList()
                })
                .ToList(),
            TenseParts = (review.TenseParts ?? [])
                .Where(part => part is not null)
                .Select(part => part with
                {
                    SentenceRange = part.SentenceRange ?? string.Empty,
                    Tense = part.Tense ?? string.Empty,
                    Reason = part.Reason ?? string.Empty,
                    Used = part.Used ?? string.Empty
                })
                .ToList()
        };
    }

    /// <summary>The best overall score across the situation's attempts, or 0 when there are none.</summary>
    public static int Best(PteTask task)
    {
        ArgumentNullException.ThrowIfNull(task);
        return task.Attempts.Count == 0 ? 0 : task.Attempts.Max(attempt => attempt.OverallScore);
    }

    /// <summary>The overall score of the newest attempt, or 0 when there are none.</summary>
    public static int Latest(PteTask task)
    {
        ArgumentNullException.ThrowIfNull(task);
        return task.Attempts.Count == 0 ? 0 : Ordered(task)[^1].OverallScore;
    }

    /// <summary>A situation is passed when its best score is at least <see cref="PassScore"/>.</summary>
    public static bool IsPassed(PteTask task) => Best(task) >= PassScore;

    /// <summary>The scores of the last five attempts, oldest first, as "55 → 72 → 85"; empty when there are none.</summary>
    public static string TrendText(PteTask task)
    {
        ArgumentNullException.ThrowIfNull(task);
        return string.Join(" → ", Ordered(task).TakeLast(5).Select(attempt => attempt.OverallScore));
    }

    /// <summary>
    /// Skill tags and grammar topics that appear in both the latest attempt and the one before it, as display labels.
    /// Punctuation issues are excluded; duplicates are removed, keeping the order they appear in the latest attempt.
    /// </summary>
    public static IReadOnlyList<string> RepeatedMistakes(PteTask task)
    {
        ArgumentNullException.ThrowIfNull(task);
        var ordered = Ordered(task);
        if (ordered.Count < 2)
            return [];

        var previous = MistakeKeys(ordered[^2]);
        if (previous.Count == 0)
            return [];

        var labels = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (key, label) in MistakeLabels(ordered[^1]))
        {
            if (previous.Contains(key) && seen.Add(key))
                labels.Add(label);
        }

        return labels;
    }

    /// <summary>Appends an attempt to the matching situation; returns the book unchanged when none matches.</summary>
    public static PteWritingBook AddAttempt(PteWritingBook book, Guid taskId, PteAttempt attempt)
    {
        ArgumentNullException.ThrowIfNull(book);
        ArgumentNullException.ThrowIfNull(attempt);
        var tasks = book.Tasks
            .Select(task => task.Id == taskId
                ? task with { Attempts = task.Attempts.Append(attempt).ToList() }
                : task)
            .ToList();
        return book with { Tasks = tasks };
    }

    /// <summary>
    /// Clips each text to <see cref="MaxTextLength"/>, keeps the newest <see cref="MaxAttemptsPerTask"/> attempts per
    /// situation, and keeps the newest <see cref="MaxTasks"/> situations by latest activity (newest attempt, else
    /// creation time).
    /// </summary>
    public static PteWritingBook Trim(PteWritingBook book)
    {
        ArgumentNullException.ThrowIfNull(book);
        var tasks = book.Tasks
            .Select(task => task with
            {
                Attempts = task.Attempts
                    .OrderBy(attempt => attempt.At)
                    .TakeLast(MaxAttemptsPerTask)
                    .Select(ClipText)
                    .ToList()
            })
            .OrderByDescending(LatestActivity)
            .Take(MaxTasks)
            .ToList();
        return book with { Tasks = tasks };
    }

    private static PteAttempt ClipText(PteAttempt attempt) =>
        attempt.Text.Length <= MaxTextLength ? attempt : attempt with { Text = attempt.Text[..MaxTextLength] };

    private static DateTimeOffset LatestActivity(PteTask task) =>
        task.Attempts.Count == 0 ? task.CreatedAt : task.Attempts.Max(attempt => attempt.At);

    private static List<PteAttempt> Ordered(PteTask task) =>
        task.Attempts.OrderBy(attempt => attempt.At).ToList();

    private static HashSet<string> MistakeKeys(PteAttempt attempt) =>
        MistakeLabels(attempt).Select(pair => pair.Key).ToHashSet(StringComparer.Ordinal);

    private static IEnumerable<(string Key, string Label)> MistakeLabels(PteAttempt attempt)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var issues = attempt.Review.SentenceReviews
            .SelectMany(sentence => sentence.Issues)
            .Where(issue => issue is not null && issue.Type != WritingIssueType.Punctuation);
        foreach (var issue in issues)
        {
            var tagKey = "tag:" + issue.Tag;
            if (seen.Add(tagKey))
                yield return (tagKey, WritingSkillTags.Label(issue.Tag));

            var topic = GrammarTopics.Resolve(issue.TopicKey);
            if (topic is not null)
            {
                var topicKey = "topic:" + topic.Key;
                if (seen.Add(topicKey))
                    yield return (topicKey, topic.Name);
            }
        }
    }
}
