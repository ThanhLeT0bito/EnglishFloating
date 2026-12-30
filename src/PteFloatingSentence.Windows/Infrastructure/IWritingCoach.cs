using PteFloatingSentence.Core;

namespace PteFloatingSentence.Windows.Infrastructure;

/// <param name="TopicNames">Selected topic names; empty means mix the built-in topics.</param>
/// <param name="Language">Language of the grammar tip.</param>
/// <param name="RecentVietnamese">Sentences already practiced in this session, to avoid repeats.</param>
public sealed record WritingRequest(
    IReadOnlyList<string> TopicNames,
    WritingLevel Level,
    WritingExplanationLanguage Language,
    IReadOnlyList<string> RecentVietnamese)
{
    /// <summary>Weak points the sentence must make the learner practice; empty for a normal sentence.</summary>
    public IReadOnlyList<WritingSkillTag> FocusTags { get; init; } = [];

    /// <summary>Kind of exercise to create; dictation uses a translate exercise.</summary>
    public WritingPracticeMode Mode { get; init; } = WritingPracticeMode.Translate;

    /// <summary>Grammar topic the sentence must drill; when set, <see cref="FocusTags"/> is ignored.</summary>
    public GrammarTopic? FocusTopic { get; init; }

    /// <summary>The learner's own language: the exercise is written and explained in it.</summary>
    public string NativeLanguage { get; init; } = MeaningLanguages.Vietnamese;
}

public interface IWritingCoach
{
    /// <summary>Generates a sentence in the learner's language with a hidden English reference and progressive tips.</summary>
    Task<WritingPrompt> GenerateAsync(WritingRequest request, CancellationToken cancellationToken = default);

    /// <summary>Checks the learner's English translation of <paramref name="prompt"/>.</summary>
    Task<WritingFeedback> CheckAsync(
        WritingPrompt prompt,
        string translation,
        WritingExplanationLanguage language,
        CancellationToken cancellationToken = default);
}
