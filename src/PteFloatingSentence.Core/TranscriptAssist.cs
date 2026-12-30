using System.Text;

namespace PteFloatingSentence.Core;

/// <summary>AI explanation of a word/phrase heard in a meeting.</summary>
public sealed record TranscriptExplanation(
    string Phrase,
    string Ipa,
    string MeaningEnglish,
    string MeaningVietnamese,
    string Example,
    string Note);

/// <summary>AI summary of a recording.</summary>
public sealed record MeetingSummary(
    string SummaryEnglish,
    string SummaryVietnamese,
    IReadOnlyList<string> ActionItems,
    IReadOnlyList<string> Decisions)
{
    /// <summary>Language of the translated summary; only used to head it.</summary>
    public string NativeLanguage { get; init; } = MeaningLanguages.Vietnamese;

    public string ToPlainText()
    {
        var sb = new StringBuilder();
        sb.AppendLine("Summary").AppendLine(SummaryEnglish).AppendLine();
        var native = MeaningLanguages.FindNative(NativeLanguage);
        sb.AppendLine(native.Code == MeaningLanguages.Vietnamese ? "Tóm tắt" : $"Summary ({native.Name})")
            .AppendLine(SummaryVietnamese);
        if (ActionItems.Count > 0)
        {
            sb.AppendLine().AppendLine("Action items");
            foreach (var item in ActionItems) sb.Append("- ").AppendLine(item);
        }
        if (Decisions.Count > 0)
        {
            sb.AppendLine().AppendLine("Decisions");
            foreach (var item in Decisions) sb.Append("- ").AppendLine(item);
        }
        return sb.ToString();
    }
}

public enum ConversationRole
{
    User,
    Assistant,
}

/// <summary>One chat turn. <paramref name="BetterWay"/>/<paramref name="Note"/> are feedback on a user turn.</summary>
public sealed record ConversationTurn(ConversationRole Role, string Text, string? BetterWay = null, string? Note = null);

/// <summary>AI answer to a user turn.</summary>
public sealed record ConversationReply(string Reply, string BetterWay, string Note);

public sealed record ConversationRecord(
    Guid Id,
    string Name,
    string Scenario,
    string Level,
    DateTimeOffset CreatedAt,
    IReadOnlyList<ConversationTurn> Turns)
{
    public string ToPlainText()
    {
        var sb = new StringBuilder();
        sb.AppendLine(Name);
        sb.AppendLine($"Scenario: {Scenario} · Level: {Level} · {CreatedAt.LocalDateTime:yyyy-MM-dd HH:mm}");
        sb.AppendLine();
        foreach (var turn in Turns)
        {
            sb.Append(turn.Role == ConversationRole.User ? "You: " : "AI: ").AppendLine(turn.Text);
            if (!string.IsNullOrWhiteSpace(turn.BetterWay))
            {
                sb.Append("    Better: ").AppendLine(turn.BetterWay);
            }
            if (!string.IsNullOrWhiteSpace(turn.Note))
            {
                sb.Append("    Note: ").AppendLine(turn.Note);
            }
        }
        return sb.ToString();
    }
}

public static class ConversationRules
{
    public const int HistoryTurns = 48;
    public const int HistoryCharacters = 12_000;
    public static readonly IReadOnlyList<string> Levels = ["A1", "A2", "B1", "B2", "C1"];

    public static string DefaultName(string scenario, DateTimeOffset createdAt)
    {
        var topic = TranscriptRecordingRules.NormalizeName(scenario, "Conversation");
        if (topic.Length > 40) topic = topic[..40].TrimEnd();
        return $"{topic} · {createdAt.LocalDateTime:yyyy-MM-dd HH:mm}";
    }

    public static string NormalizeLevel(string? level) =>
        Levels.FirstOrDefault(l => string.Equals(l, level?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? "B2";

    /// <summary>Keep the opening exchange and a contiguous recent thread. Exclude coaching from spoken dialogue.</summary>
    public static IReadOnlyList<ConversationTurn> SelectHistory(IReadOnlyList<ConversationTurn> turns)
    {
        var selected = new List<ConversationTurn>();
        int remaining = HistoryCharacters;
        int openingCount = Math.Min(2, turns.Count);
        for (int i = 0; i < openingCount; i++)
        {
            var text = turns[i].Text;
            if (text.Length > 1500) text = text[..1500] + "…";
            selected.Add(new ConversationTurn(turns[i].Role, text));
            remaining -= text.Length;
        }

        for (int i = turns.Count - 1; i >= openingCount && selected.Count < HistoryTurns; i--)
        {
            var text = turns[i].Text;
            if (text.Length > remaining)
            {
                if (i != turns.Count - 1) break;
                text = "…" + text[^(remaining - 1)..];
            }
            selected.Add(new ConversationTurn(turns[i].Role, text));
            remaining -= text.Length;
        }
        selected.Reverse(openingCount, selected.Count - openingCount);
        return selected;
    }

    /// <summary>
    /// Text worth sending: trims, collapses spaces. Null when nothing (or only filler) was said.
    /// </summary>
    public static string? CleanUtterance(string? text)
    {
        var cleaned = string.Join(' ', (text ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        var letters = cleaned.Count(char.IsLetter);
        return letters < 2 ? null : cleaned;
    }
}
