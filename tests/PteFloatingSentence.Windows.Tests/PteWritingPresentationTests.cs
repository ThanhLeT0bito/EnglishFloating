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
        Assert.AreEqual("Time's up", PteWritingPresentation.TimerText(0));
        Assert.AreEqual("Time's up", PteWritingPresentation.TimerText(-30));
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

        Assert.AreEqual("Sentences 1–2: kể chuyện đã xảy ra → Past simple ✓", PteWritingPresentation.TensePartLine(used));
        Assert.AreEqual("Sentence 4: thói quen → Present simple ✗", PteWritingPresentation.TensePartLine(wrong));
    }

    private static readonly DateTimeOffset At = new(2026, 11, 4, 9, 0, 0, TimeSpan.FromHours(7));

    private static PteAttempt ReviewedAttempt(DateTimeOffset at, int score, int words, string text = "My answer.") => new()
    {
        At = at,
        Text = text,
        WordCount = words,
        OverallScore = score,
        Review = new PteReview
        {
            OverallComment = "Good start.",
            CriterionScores = [new PteCriterionScore(PteCriterion.GrammarTense, 70), new PteCriterionScore(PteCriterion.Vocabulary, 60)],
            NotReviewed = [PteCriterion.Spelling],
            TenseParts = [new PteTensePart("1", "Past simple", "kể chuyện", true)],
            SentenceReviews =
            [
                new PteSentenceReview("I go there.", "I went there.")
                {
                    Issues = [new WritingIssue(WritingIssueType.Grammar, "go", "went", "Use the past simple.")]
                },
                new PteSentenceReview("It was fun.", "It was fun.")
            ],
            ModelAnswer = "Last weekend I went to the park."
        }
    };

    [TestMethod]
    public void ReviewView_ShowsPracticeScoreCriteriaTensesSentencesAndModelAnswer()
    {
        var view = PteWritingPresentation.ReviewView(WritingLevel.Easy, ReviewedAttempt(At, 64, 60));

        Assert.AreEqual("Practice score 64/100 · Good start.", view.Score);
        CollectionAssert.AreEqual(
            new[] { "Grammar & tense: 70", "Vocabulary: 60", "Spelling: not reviewed", "Covers the points: not reviewed" },
            view.Criteria.ToArray());
        CollectionAssert.AreEqual(new[] { "Sentence 1: kể chuyện → Past simple ✓" }, view.TenseLines.ToArray());
        CollectionAssert.AreEqual(
            new[] { "I go there.\n→ I went there.\nUse the past simple.", "It was fun.\n→ It was fun." },
            view.Sentences.ToArray());
        Assert.AreEqual("Last weekend I went to the park.", view.ModelAnswer);
    }

    [TestMethod]
    public void ReviewView_WarnsAboutTheCapOutsideTheFormBandOnEveryLevel()
    {
        StringAssert.Contains(PteWritingPresentation.ReviewView(WritingLevel.Easy, ReviewedAttempt(At, 50, 30)).Score,
            "Score capped at 50: write 40–80 words");
        StringAssert.Contains(PteWritingPresentation.ReviewView(WritingLevel.Medium, ReviewedAttempt(At, 50, 40)).Score,
            "Score capped at 50: write 50–120 words");
        Assert.IsFalse(PteWritingPresentation.ReviewView(WritingLevel.Easy, ReviewedAttempt(At, 64, 60)).Score.Contains("capped"));
    }

    [TestMethod]
    public void AttemptRows_AreNewestFirstNumberedInWritingOrderWithTheirReview()
    {
        var task = new PteTask
        {
            Level = WritingLevel.Easy,
            Attempts = [ReviewedAttempt(At.AddDays(1), 70, 60, "second"), ReviewedAttempt(At, 55, 60, "first")]
        };

        var rows = PteWritingPresentation.AttemptRows(task);

        Assert.AreEqual(2, rows.Count);
        Assert.AreEqual("second", rows[0].Text);
        StringAssert.StartsWith(rows[0].Label, "Attempt 2 · ");
        StringAssert.Contains(rows[0].Label, "70/100");
        StringAssert.StartsWith(rows[1].Label, "Attempt 1 · ");
        Assert.AreEqual("Practice score 70/100 · Good start.", rows[0].Review.Score);
        Assert.AreEqual("Last weekend I went to the park.", rows[1].Review.ModelAnswer);
    }

    [TestMethod]
    public void RevealedTips_FollowTheAvailableTiers()
    {
        var noVocabulary = new WritingTips([], "Use the past simple.", "Last weekend");

        CollectionAssert.AreEqual(new[] { "Guide: Use the past simple." }, PteWritingPresentation.RevealedTips(noVocabulary, 1).ToArray());
        CollectionAssert.AreEqual(
            new[] { "Guide: Use the past simple.", "Starter: Last weekend" },
            PteWritingPresentation.RevealedTips(noVocabulary, 2).ToArray());
        var all = new WritingTips([new WritingVocabularyHint("bà", "grandmother", "noun")], "Use the past simple.", "Last weekend");
        CollectionAssert.AreEqual(
            new[] { "Vocabulary: grandmother — bà", "Guide: Use the past simple.", "Starter: Last weekend" },
            PteWritingPresentation.RevealedTips(all, 3).ToArray());
        Assert.AreEqual(0, PteWritingPresentation.RevealedTips(all, 0).Count);
    }

    [TestMethod]
    public void RepeatedText_IsEmptyWhenNothingRepeats()
    {
        Assert.AreEqual(string.Empty, PteWritingPresentation.RepeatedText(new PteTask()));
        var issue = new WritingIssue(WritingIssueType.Grammar, "go", "went", "why") { Tag = WritingSkillTag.Tense, TopicKey = "past-simple" };
        PteAttempt With(DateTimeOffset at) => new()
        {
            At = at,
            Review = new PteReview { SentenceReviews = [new PteSentenceReview("s", "c") { Issues = [issue] }] }
        };
        var task = new PteTask { Attempts = [With(At), With(At.AddDays(1))] };
        var expected = "Repeated: " + string.Join(", ", PteTaskRules.RepeatedMistakes(task));
        Assert.AreEqual(expected, PteWritingPresentation.RepeatedText(task));
        Assert.AreNotEqual("Repeated: ", expected);
    }

    [TestMethod]
    public void NextTopic_UsesOnlySelectedTopics_AndSkipsTheLastOne()
    {
        var a = WritingTopics.BuiltIn[0].Key;
        var b = WritingTopics.BuiltIn[1].Key;
        var settings = AppSettings.Default with { SelectedWritingTopicKeys = [a, b] };
        for (var seed = 0; seed < 20; seed++)
        {
            Assert.AreEqual(b, PteWritingPresentation.NextTopic(settings, a, new Random(seed)).Key);
            Assert.AreEqual(a, PteWritingPresentation.NextTopic(settings, b, new Random(seed)).Key);
        }
    }

    [TestMethod]
    public void NextTopic_OneSelected_IsAlwaysThatTopic()
    {
        var a = WritingTopics.BuiltIn[2].Key;
        var settings = AppSettings.Default with { SelectedWritingTopicKeys = [a] };
        Assert.AreEqual(a, PteWritingPresentation.NextTopic(settings, a, new Random(1)).Key);
    }

    [TestMethod]
    public void NextTopic_NoneSelected_UsesBuiltInTopics()
    {
        var settings = AppSettings.Default with { SelectedWritingTopicKeys = [] };
        var keys = WritingTopics.BuiltIn.Select(topic => topic.Key).ToHashSet();
        for (var seed = 0; seed < 20; seed++)
            Assert.IsTrue(keys.Contains(PteWritingPresentation.NextTopic(settings, null, new Random(seed)).Key));
    }
}
