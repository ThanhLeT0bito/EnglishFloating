using PteFloatingSentence.Core;

namespace PteFloatingSentence.Windows;

/// <summary>
/// WPF-free text and colour choices for the PTE Writing page: the live word counter and its colour, the countdown
/// timer, the criterion labels, the score trend, the tip button and a tense-guide line. Each helper is tiny and tested;
/// the page turns the colours into brushes and the strings into controls.
/// </summary>
public static class PteWritingPresentation
{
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

    /// <summary>The countdown as "mm:ss" while time is left, then "Hết giờ" at or below zero.</summary>
    public static string TimerText(int secondsRemaining)
    {
        if (secondsRemaining <= 0)
            return "Hết giờ";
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

    /// <summary>One tense-guide line, e.g. "Câu 1–2: kể chuyện đã xảy ra → Past simple ✓".</summary>
    public static string TensePartLine(PteTensePart part) =>
        $"Câu {part.SentenceRange}: {part.Reason} → {part.Tense} {(part.UsedCorrectly ? "✓" : "✗")}";
}
