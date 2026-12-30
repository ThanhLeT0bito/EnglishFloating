using PteFloatingSentence.Core;

namespace PteFloatingSentence.Windows.Infrastructure;

/// <param name="Topic">The topic the situation is about (built-in or custom).</param>
/// <param name="Level">The level, which picks the task: Easy paragraph, Medium email, Hard essay.</param>
/// <param name="Language">Language of the tips' explanations.</param>
/// <param name="RecentTitles">Titles already written for this topic and level, so situations are not repeated.</param>
public sealed record PteGenerateRequest(
    WritingTopic Topic,
    WritingLevel Level,
    WritingExplanationLanguage Language,
    IReadOnlyList<string> RecentTitles)
{
    /// <summary>The learner's own language, for the translation, the vocabulary meanings and native explanations.</summary>
    public string NativeLanguage { get; init; } = MeaningLanguages.Vietnamese;
}

/// <summary>Writes PTE Writing situations and reviews the learner's text about them.</summary>
public interface IPteWritingCoach
{
    /// <summary>Generates a new situation with its points and three tip tiers; the task has no attempts yet.</summary>
    Task<PteTask> GenerateAsync(PteGenerateRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reviews <paramref name="text"/> written for <paramref name="task"/>. The review carries the criterion scores
    /// only; the overall score is computed locally with <see cref="PteTaskRules.OverallScore"/>.
    /// </summary>
    Task<PteReview> ReviewAsync(
        PteTask task,
        string text,
        WritingExplanationLanguage language,
        CancellationToken cancellationToken = default,
        string nativeLanguage = MeaningLanguages.Vietnamese);
}
