namespace PteFloatingSentence.Core.Tests;

/// <summary>Stage 6 (PTE Writing) becoming available: its own targets, progress, today's plan, and the
/// coming-soon path kept alive by a synthetic stage with no exercises.</summary>
[TestClass]
public sealed class RoadmapPteStageTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 16, 9, 0, 0, TimeSpan.FromHours(7));
    private static readonly RoadmapStage Stage6 = WritingRoadmap.Find("paragraphs-pte")!;

    private static WritingHistory PteChecks(WritingHistory history, int score, int count, WritingLevel level = WritingLevel.Easy)
    {
        for (var i = 0; i < count; i++)
            history = WritingHistoryRules.RecordCheckScore(history, new WritingCheckRecord(Now, WritingPracticeMode.PteWriting, level, score));
        return history;
    }

    [TestMethod]
    public void Stage6_IsAvailableWithPteExercisesNoTopicsAndItsOwnTargets()
    {
        Assert.IsTrue(Stage6.IsAvailable);
        Assert.IsTrue(Stage6.IsPteWriting);
        Assert.AreEqual(0, Stage6.TopicKeys.Count);
        Assert.AreEqual(10, Stage6.RequiredSentences);
        Assert.AreEqual(70, Stage6.PassScore);
        CollectionAssert.AreEqual(
            new[]
            {
                new RoadmapPractice(WritingPracticeMode.PteWriting, WritingLevel.Easy),
                new RoadmapPractice(WritingPracticeMode.PteWriting, WritingLevel.Medium),
                new RoadmapPractice(WritingPracticeMode.PteWriting, WritingLevel.Hard)
            },
            Stage6.Practices.ToArray());
        StringAssert.DoesNotMatch(Stage6.Goal, new System.Text.RegularExpressions.Regex("Coming soon"));

        // Stages 1-5 keep the defaults.
        Assert.AreEqual(RoadmapRules.RequiredSentences, WritingRoadmap.All[0].RequiredSentences);
        Assert.AreEqual(RoadmapRules.PassScore, WritingRoadmap.All[0].PassScore);
    }

    [TestMethod]
    public void Stage6_StartsAtZeroPercentAndNeedsNoLessonsOrDrills()
    {
        var progress = RoadmapRules.Progress(WritingHistory.Empty, Stage6, Now);

        Assert.IsTrue(progress.LessonsComplete, "no topics means the lessons part is done");
        Assert.IsTrue(progress.DrillsComplete, "no topics means the drills part is done");
        Assert.AreEqual(0, progress.NeedsReview.Count);
        Assert.IsFalse(progress.IsComplete, "no situations written yet");
        Assert.AreEqual(0, progress.Percent);
    }

    [DataTestMethod]
    [DataRow(1, 70, 10)]
    [DataRow(5, 70, 50)]
    [DataRow(5, 100, 50)]
    [DataRow(10, 35, 50)]
    [DataRow(10, 0, 0)]
    [DataRow(10, 69, 98)]
    public void Stage6_PercentFollowsSituationsAndTheirAverage(int situations, int score, int percent)
    {
        var progress = RoadmapRules.Progress(PteChecks(WritingHistory.Empty, score, situations), Stage6, Now);

        Assert.AreEqual(percent, progress.Percent);
        Assert.IsFalse(progress.IsComplete);
    }

    [TestMethod]
    public void Stage6_CompletesWithTenSituationsAveragingSeventy()
    {
        var history = PteChecks(WritingHistory.Empty, 70, 10);

        var progress = RoadmapRules.Progress(history, Stage6, Now);

        Assert.AreEqual(10, progress.Sentences);
        Assert.AreEqual(70, progress.RecentAverage);
        Assert.IsTrue(progress.SentencesComplete);
        Assert.IsTrue(progress.MeetsTargets);
        Assert.IsTrue(progress.IsComplete);
        Assert.AreEqual(100, progress.Percent);
    }

    [TestMethod]
    public void Stage6_NotCompleteBelowTenSituationsOrBelowSeventyAverage()
    {
        var tooFew = RoadmapRules.Progress(PteChecks(WritingHistory.Empty, 90, 9), Stage6, Now);
        Assert.IsFalse(tooFew.SentencesComplete, "nine situations is not enough");

        var tooLow = RoadmapRules.Progress(PteChecks(WritingHistory.Empty, 69, 10), Stage6, Now);
        Assert.AreEqual(69, tooLow.RecentAverage);
        Assert.IsFalse(tooLow.SentencesComplete, "the average must reach 70");
    }

    [TestMethod]
    public void Stage6_IsUpcomingNotComingSoonForANewLearnerAndCanBeChosen()
    {
        var overview = RoadmapRules.Overview(WritingHistory.Empty, Now);
        Assert.AreEqual(RoadmapStageState.Upcoming, overview[^1].State);
        Assert.AreNotEqual(RoadmapStageState.ComingSoon, overview[^1].State);

        var chosen = RoadmapRules.ChooseStage(WritingHistory.Empty, "paragraphs-pte");
        Assert.AreEqual("paragraphs-pte", chosen.RoadmapStageKey);
        Assert.AreEqual("paragraphs-pte", WritingHistoryRules.Normalize(chosen).RoadmapStageKey);
        Assert.AreEqual("paragraphs-pte", RoadmapRules.CurrentStage(chosen, Now).Key);
    }

    [TestMethod]
    public void Stage6_TodayPlan_OnlyAppliesOnePteSituationWithNoLearnOrDrill()
    {
        var progress = RoadmapRules.Progress(WritingHistory.Empty, Stage6, Now);

        var plan = RoadmapRules.TodayPlan(WritingHistory.Empty, progress, Now);

        CollectionAssert.AreEqual(new[] { RoadmapStepKind.Apply }, plan.Select(step => step.Kind).ToArray());
        Assert.AreEqual(WritingPracticeMode.PteWriting, plan[0].Practice.Mode);
        Assert.AreEqual(1, plan[0].Sentences, "a PTE apply step is one situation");
    }

    [TestMethod]
    public void Stage6_TodayPlan_ReviewUsesTranslateHardWhenGrammarNeedsReview()
    {
        var history = WritingHistory.Empty;
        var issue = new WritingIssue(WritingIssueType.Grammar, "a", "the", "") { TopicKey = "articles" };
        for (var i = 0; i < 3; i++)
            history = WritingHistoryRules.RecordFeedback(history, WritingPracticeMode.Translate, $"Câu {i}", "x", new WritingFeedback(60, WritingVerdict.Almost, "y", null, "", [issue]), Now);

        var plan = RoadmapRules.TodayPlan(history, RoadmapRules.Progress(history, Stage6, Now), Now);

        Assert.AreEqual(RoadmapStepKind.Review, plan[0].Kind);
        Assert.AreEqual("articles", plan[0].Topic!.Key);
        Assert.AreEqual(WritingPracticeMode.Translate, plan[0].Practice.Mode);
        Assert.AreEqual(WritingLevel.Hard, plan[0].Practice.Level);
        Assert.AreEqual(RoadmapStepKind.Apply, plan[^1].Kind);
        Assert.AreEqual(WritingPracticeMode.PteWriting, plan[^1].Practice.Mode);
    }

    [TestMethod]
    public void SyntheticStageWithNoExercises_StaysComingSoonAndZeroPercent()
    {
        var synthetic = new RoadmapStage(99, "synthetic", "Synthetic", "Giả lập", "C1", "No exercises yet.", [], []);

        Assert.IsFalse(synthetic.IsAvailable, "no exercises means coming soon");
        Assert.IsFalse(synthetic.IsPteWriting);

        var progress = RoadmapRules.Progress(WritingHistory.Empty, synthetic, Now);
        Assert.AreEqual(0, progress.Percent);
        Assert.IsFalse(progress.IsComplete);
        Assert.IsFalse(progress.MeetsTargets);
    }
}
