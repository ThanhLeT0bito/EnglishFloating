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
    public string ToPlainText()
    {
        var sb = new StringBuilder();
        sb.AppendLine("Summary").AppendLine(SummaryEnglish).AppendLine();
        sb.AppendLine("Tóm tắt").AppendLine(SummaryVietnamese);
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
    public const int HistoryTurns = 12;
    public static readonly IReadOnlyList<string> Levels = ["B1", "B2", "C1"];

    public static string DefaultName(string scenario, DateTimeOffset createdAt)
    {
        var topic = TranscriptRecordingRules.NormalizeName(scenario, "Conversation");
        if (topic.Length > 40) topic = topic[..40].TrimEnd();
        return $"{topic} · {createdAt.LocalDateTime:yyyy-MM-dd HH:mm}";
    }

    public static string NormalizeLevel(string? level) =>
        Levels.FirstOrDefault(l => string.Equals(l, level?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? "B2";

    /// <summary>The last <see cref="HistoryTurns"/> turns as "You:/AI:" lines for the prompt.</summary>
    public static string FormatHistory(IReadOnlyList<ConversationTurn> turns)
    {
        var sb = new StringBuilder();
        foreach (var turn in turns.Skip(Math.Max(0, turns.Count - HistoryTurns)))
        {
            sb.Append(turn.Role == ConversationRole.User ? "Learner: " : "Partner: ").AppendLine(turn.Text);
        }
        return sb.ToString();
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
