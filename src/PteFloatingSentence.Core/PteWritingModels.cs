namespace PteFloatingSentence.Core;

/// <summary>A scored writing trait. Each level scores a subset; the overall score is their weighted average.</summary>
public enum PteCriterion
{
    /// <summary>Grammar and tense accuracy (Easy).</summary>
    GrammarTense = 0,

    /// <summary>Grammar usage and mechanics (Email and Essay).</summary>
    Grammar = 1,

    /// <summary>Vocabulary choice.</summary>
    Vocabulary = 2,

    /// <summary>Spelling.</summary>
    Spelling = 3,

    /// <summary>Whether the required points are covered.</summary>
    CoversPoints = 4,

    /// <summary>Email format and tone.</summary>
    FormatTone = 5,

    /// <summary>Essay content and argument.</summary>
    Content = 6,

    /// <summary>Essay structure and coherence.</summary>
    StructureCoherence = 7,

    /// <summary>Essay vocabulary range.</summary>
    VocabularyRange = 8,

    /// <summary>Essay length and basic form. Scored by the app, never by the AI.</summary>
    Form = 9,

    /// <summary>Essay range and precision of expression.</summary>
    GeneralLinguisticRange = 10
}

/// <summary>One criterion's score, 0–100.</summary>
public sealed record PteCriterionScore(PteCriterion Criterion, int Score);

/// <summary>One sentence of the answer with its corrected form and the issues found in it.</summary>
public sealed record PteSentenceReview(string Sentence, string Corrected)
{
    /// <summary>Problems in this sentence, reusing the Writing page's issue shape.</summary>
    public IReadOnlyList<WritingIssue> Issues { get; init; } = [];
}

/// <summary>A span of the answer, the tense that fits it, why, and whether the learner used that tense correctly.</summary>
public sealed record PteTensePart(string SentenceRange, string Tense, string Reason, bool UsedCorrectly)
{
    /// <summary>The tense the learner actually used in this part when <see cref="UsedCorrectly"/> is false, else empty.</summary>
    public string Used { get; init; } = string.Empty;
}

/// <summary>How the learner's text covers one step of the plan.</summary>
public enum PtePlanStatus
{
    /// <summary>The step is there and well done.</summary>
    Good = 0,

    /// <summary>The step is there but needs moving, splitting, adding to or cutting.</summary>
    NeedsWork = 1,

    /// <summary>The learner's text does not do this step.</summary>
    Missing = 2
}

/// <summary>
/// One step of the ideal order of ideas for a situation, and the learner's side of it: <see cref="LearnerSentences"/>
/// is the 1-based sentence range that does the step ("2", "3–4", or empty when missing), <see cref="Note"/> what to change.
/// </summary>
public sealed record PtePlanStep(
    string Step,
    string Says,
    string Tense,
    string Example,
    string LearnerSentences,
    PtePlanStatus Status,
    string Note);

/// <summary>The AI's full review of one attempt. Shown as score, mistakes, sentences, tense guide, plan, improved text, then model answer.</summary>
public sealed record PteReview
{
    /// <summary>A 1–2 sentence overall comment.</summary>
    public string OverallComment { get; init; } = string.Empty;

    /// <summary>The per-criterion scores the AI returned.</summary>
    public IReadOnlyList<PteCriterionScore> CriterionScores { get; init; } = [];

    /// <summary>Each sentence of the answer with its correction and issues.</summary>
    public IReadOnlyList<PteSentenceReview> SentenceReviews { get; init; } = [];

    /// <summary>The answer split into parts, each naming the tense that fits and whether it was used correctly.</summary>
    public IReadOnlyList<PteTensePart> TenseParts { get; init; } = [];

    /// <summary>A model answer for the same situation, level and word range.</summary>
    public string ModelAnswer { get; init; } = string.Empty;

    /// <summary>The ideal order of ideas (3–6 steps) with how the learner's text covers each; empty for old attempts.</summary>
    public IReadOnlyList<PtePlanStep> Plan { get; init; } = [];

    /// <summary>1–2 sentences on the learner's order of ideas, in the explanation language; empty for old attempts.</summary>
    public string StructureComment { get; init; } = string.Empty;

    /// <summary>The learner's own text corrected and reorganized to follow <see cref="Plan"/>; empty for old attempts.</summary>
    public string ImprovedText { get; init; } = string.Empty;

    /// <summary>Criteria the AI did not return; scored 0 and shown as "not reviewed", never invented.</summary>
    public IReadOnlyList<PteCriterion> NotReviewed { get; init; } = [];

    /// <summary>An empty review.</summary>
    public static PteReview Empty { get; } = new();
}

/// <summary>One saved attempt at a situation, with its locally computed scores and the full AI review.</summary>
public sealed record PteAttempt
{
    /// <summary>When the attempt was checked.</summary>
    public DateTimeOffset At { get; init; }

    /// <summary>The learner's text.</summary>
    public string Text { get; init; } = string.Empty;

    /// <summary>Words counted locally with <see cref="PteTaskRules.CountWords"/>.</summary>
    public int WordCount { get; init; }

    /// <summary>Seconds spent writing when the countdown was on; null when the timer was off.</summary>
    public int? SecondsSpent { get; init; }

    /// <summary>How many tip tiers the learner opened before writing, 0–3.</summary>
    public int TipsOpened { get; init; }

    /// <summary>The overall score 0–100 (<see cref="PteTaskRules.OverallScore"/>).</summary>
    public int OverallScore { get; init; }

    /// <summary>The criterion scores used for the overall score, after missing criteria count 0.</summary>
    public IReadOnlyList<PteCriterionScore> CriterionScores { get; init; } = [];

    /// <summary>The full review the attempt was scored from.</summary>
    public PteReview Review { get; init; } = PteReview.Empty;
}

/// <summary>One situation and the attempts written for it.</summary>
public sealed record PteTask
{
    /// <summary>Stable identifier.</summary>
    public Guid Id { get; init; }

    /// <summary>When the situation was generated.</summary>
    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>The topic's key (built-in slug or custom key).</summary>
    public string TopicKey { get; init; } = string.Empty;

    /// <summary>The topic's display name.</summary>
    public string TopicName { get; init; } = string.Empty;

    /// <summary>The level, which picks the task format.</summary>
    public WritingLevel Level { get; init; }

    /// <summary>The situation's title.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>The situation text (English).</summary>
    public string Situation { get; init; } = string.Empty;

    /// <summary>
    /// A translation of the situation (Easy and Medium), in <see cref="TranslationLanguage"/> despite the name, which
    /// is kept for saved files; empty when none.
    /// </summary>
    public string VietnameseTranslation { get; init; } = string.Empty;

    /// <summary>The learner's language the situation was made for. Files from before this field are Vietnamese.</summary>
    public string TranslationLanguage { get; init; } = MeaningLanguages.Vietnamese;

    /// <summary>The points the writing must cover.</summary>
    public IReadOnlyList<string> Points { get; init; } = [];

    /// <summary>The tiered help shown behind the Tip button.</summary>
    public WritingTips Tips { get; init; } = WritingTips.Empty;

    /// <summary>The model answer from the first review.</summary>
    public string ModelAnswer { get; init; } = string.Empty;

    /// <summary>The saved attempts.</summary>
    public IReadOnlyList<PteAttempt> Attempts { get; init; } = [];
}

/// <summary>Root of <c>writing-essays.json</c>: all saved PTE Writing situations.</summary>
public sealed record PteWritingBook
{
    /// <summary>Schema version.</summary>
    public int Version { get; init; } = 1;

    /// <summary>The saved situations.</summary>
    public IReadOnlyList<PteTask> Tasks { get; init; } = [];

    /// <summary>An empty book.</summary>
    public static PteWritingBook Empty { get; } = new();
}
