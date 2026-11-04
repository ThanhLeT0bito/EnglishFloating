using PteFloatingSentence.Core;

namespace PteFloatingSentence.Windows.Tests;

/// <summary>The WPF-free text and colour choices for the PTE Writing page.</summary>
[TestClass]
public sealed class PteWritingPresentationTests
{
    [TestMethod]
    public void CounterText_ShowsCountAndTheLevelsRange()
    {
        Assert.AreEqual("62 / 40–80 words", PteWritingPresentation.CounterText(62, WritingLevel.Easy));
        Assert.AreEqual("0 / 80–120 words", PteWritingPresentation.CounterText(0, WritingLevel.Medium));
        Assert.AreEqual("250 / 200–300 words", PteWritingPresentation.CounterText(250, WritingLevel.Hard));
    }

    [TestMethod]
    public void RangeColor_IsGreyBelowGreenInsideRedAbove()
    {
        var below = PteWritingPresentation.RangeColor(PteRangeState.Below);
        var inside = PteWritingPresentation.RangeColor(PteRangeState.Inside);
        var above = PteWritingPresentation.RangeColor(PteRangeState.Above);

        Assert.AreNotEqual(below, inside);
        Assert.AreNotEqual(inside, above);
        Assert.AreNotEqual(below, above);
        // Each is an ARGB hex the page can turn into a brush.
        foreach (var colour in new[] { below, inside, above })
            StringAssert.Matches(colour, new System.Text.RegularExpressions.Regex("^#FF[0-9A-Fa-f]{6}$"));
    }

    [TestMethod]
    public void TimerText_IsMinutesAndSecondsUntilZeroThenHetGio()
    {
        Assert.AreEqual("08:41", PteWritingPresentation.TimerText(521));
        Assert.AreEqual("10:00", PteWritingPresentation.TimerText(600));
        Assert.AreEqual("00:05", PteWritingPresentation.TimerText(5));
        Assert.AreEqual("Hết giờ", PteWritingPresentation.TimerText(0));
        Assert.AreEqual("Hết giờ", PteWritingPresentation.TimerText(-30));
    }

    [TestMethod]
    public void CriterionLabel_IsTheShortEnglishName()
    {
        Assert.AreEqual("Grammar & tense", PteWritingPresentation.CriterionLabel(PteCriterion.GrammarTense));
        Assert.AreEqual("Vocabulary", PteWritingPresentation.CriterionLabel(PteCriterion.Vocabulary));
        Assert.AreEqual("Spelling", PteWritingPresentation.CriterionLabel(PteCriterion.Spelling));
        Assert.AreEqual("Covers the points", PteWritingPresentation.CriterionLabel(PteCriterion.CoversPoints));
        Assert.AreEqual("Format & tone", PteWritingPresentation.CriterionLabel(PteCriterion.FormatTone));
        Assert.AreEqual("Grammar", PteWritingPresentation.CriterionLabel(PteCriterion.Grammar));
        Assert.AreEqual("Content", PteWritingPresentation.CriterionLabel(PteCriterion.Content));
        Assert.AreEqual("Structure & coherence", PteWritingPresentation.CriterionLabel(PteCriterion.StructureCoherence));
        Assert.AreEqual("Vocabulary range", PteWritingPresentation.CriterionLabel(PteCriterion.VocabularyRange));
    }

    [TestMethod]
    public void TipButtonText_IsTipNOverTotal()
    {
        Assert.AreEqual("Tip 0/3", PteWritingPresentation.TipButtonText(0, 3));
        Assert.AreEqual("Tip 2/3", PteWritingPresentation.TipButtonText(2, 3));
        Assert.AreEqual("Tip 3/3", PteWritingPresentation.TipButtonText(5, 3), "the shown number never passes the total");
    }

    [TestMethod]
    public void TrendText_DelegatesToTaskRules()
    {
        var task = new PteTask
        {
            Attempts =
            [
                new PteAttempt { At = new DateTimeOffset(2026, 11, 1, 9, 0, 0, TimeSpan.Zero), OverallScore = 55 },
                new PteAttempt { At = new DateTimeOffset(2026, 11, 2, 9, 0, 0, TimeSpan.Zero), OverallScore = 72 },
                new PteAttempt { At = new DateTimeOffset(2026, 11, 3, 9, 0, 0, TimeSpan.Zero), OverallScore = 85 }
            ]
        };

        Assert.AreEqual(PteTaskRules.TrendText(task), PteWritingPresentation.TrendText(task));
        Assert.AreEqual("55 → 72 → 85", PteWritingPresentation.TrendText(task));
    }

    [TestMethod]
    public void TensePartLine_ShowsRangeReasonTenseAndATick()
    {
        var used = new PteTensePart("1–2", "Past simple", "kể chuyện đã xảy ra", true);
        var wrong = new PteTensePart("4", "Present simple", "thói quen", false);

        Assert.AreEqual("Câu 1–2: kể chuyện đã xảy ra → Past simple ✓", PteWritingPresentation.TensePartLine(used));
        Assert.AreEqual("Câu 4: thói quen → Present simple ✗", PteWritingPresentation.TensePartLine(wrong));
    }
}
