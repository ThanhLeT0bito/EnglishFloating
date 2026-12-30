using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace PteFloatingSentence.Core;

public enum TrainerOutcome { Missed, Revealed, Recalled, Transferred, SelfChecked }

public sealed record TrainerReview(Guid AttemptId, string GroupKey, DateOnly Day, TrainerOutcome Outcome)
{
    public DateTimeOffset? At { get; init; }
    [JsonIgnore]
    public DateOnly Due => Day.AddDays(Outcome == TrainerOutcome.Transferred ? 3 : 1);
}

/// <summary>One saved correction followed by an independent application of the same skill.</summary>
public sealed class MistakeTrainer
{
    public static string Key(WritingMistake mistake) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(WritingHistoryRules.SameMistakeKey(mistake))));

    public static IReadOnlyList<WritingMistakeGroup> Select(WritingHistory history, DateOnly today, int limit)
    {
        var latest = history.TrainerReviews.GroupBy(r => r.GroupKey).ToDictionary(g => g.Key, g => g.Last());
        return WritingHistoryRules.RecentMistakeGroups(history, WritingHistoryRules.MaxMistakes)
            .Where(g => IsUsable(g.Latest))
            .Where(g => !latest.TryGetValue(Key(g.Latest), out var review) || review.Due <= today ||
                (review.At is { } at ? g.Latest.At > at : WritingHistoryRules.DayOf(g.Latest.At) > review.Day))
            .OrderByDescending(g => g.Count).ThenByDescending(g => g.Latest.At)
            .Take(limit).ToArray();
    }

    public static bool IsUsable(WritingMistake m) =>
        !string.IsNullOrWhiteSpace(m.Answer) && !string.IsNullOrWhiteSpace(m.Corrected)
        && m.Type != WritingIssueType.Punctuation && !WritingTextMatch.SameWords(m.Answer, m.Corrected)
        && !WritingFeedbackRules.IsFormattingOnly(new(m.Type, m.Original, m.Suggestion, m.Explanation));

    private readonly WritingMistake _mistake;
    private readonly TransferExamples? _example;
    private string? _expected;
    private string _correction;
    public string Prompt { get; private set; }
    public string Feedback { get; private set; } = "";
    public bool Reviewing { get; private set; }
    public bool Transferring { get; private set; }
    public TrainerOutcome Outcome { get; private set; }
    public string ActionLabel => Reviewing ? (Transferring ? "Next" : "Try a new sentence")
        : _expected is null ? "Compare" : "Check";

    public MistakeTrainer(WritingMistake mistake, bool allowExample = true)
    {
        _mistake = mistake;
        _example = allowExample ? TransferExamples.For(mistake) : null;
        _correction = mistake.Corrected;
        Prompt = $"Rewrite this sentence.\n{mistake.Answer}";
        if (mistake.Answer.Length >= WritingHistoryRules.MaxTextLength ||
            mistake.Corrected.Length >= WritingHistoryRules.MaxTextLength ||
            WritingTextMatch.Words(mistake.Suggestion).Count == 0) return;

        var issue = new WritingIssue(mistake.Type, mistake.Original, mistake.Suggestion, mistake.Explanation);
        // Asking for the same highlight twice detects a second independent occurrence.
        if (WritingFeedbackRules.MapHighlights(mistake.Answer, [issue, issue]) is not [var match]) return;
        var left = mistake.Answer[..match.Start];
        var right = mistake.Answer[(match.Start + match.Length)..];
        if (!WritingTextMatch.SameWords(left + mistake.Suggestion + right, mistake.Corrected)) return;
        Prompt = $"{left}___{right} ({mistake.Original.Trim()})";
        _expected = mistake.Suggestion;
    }

    public void Submit(string answer)
    {
        if (Reviewing || string.IsNullOrWhiteSpace(answer)) return;
        var outcome = _expected is null ? TrainerOutcome.SelfChecked
            : !WritingTextMatch.SameWords(answer, _expected) ? TrainerOutcome.Missed
            : Transferring ? TrainerOutcome.Transferred : TrainerOutcome.Recalled;
        Review(outcome);
    }

    public void Reveal()
    {
        if (!Reviewing) Review(TrainerOutcome.Revealed);
    }

    private void Review(TrainerOutcome outcome)
    {
        Outcome = outcome;
        Reviewing = true;
        var message = outcome switch
        {
            TrainerOutcome.Recalled or TrainerOutcome.Transferred => "Correct!",
            TrainerOutcome.SelfChecked => "Compare your sentence with the example and explanation.",
            TrainerOutcome.Missed => "Check the correction below.",
            _ => "Correction"
        };
        Feedback = $"{message}\n{_correction}\n{_mistake.Explanation}".Trim();
    }

    public void StartTransfer(WritingPrompt? generated = null)
    {
        if (!Reviewing && !Transferring) return;
        Reviewing = false;
        Transferring = true;
        Feedback = "";
        _expected = generated is null ? _example?.Answer : null;
        Prompt = generated is not null ? $"Translate into English.\n{generated.Vietnamese}"
            : _example?.Prompt ?? $"Write a different sentence practising {WritingSkillTags.Label(_mistake.Tag)}.";
        _correction = generated?.ReferenceEnglish ?? _example?.CompletedSentence ?? _mistake.Corrected;
    }
}
