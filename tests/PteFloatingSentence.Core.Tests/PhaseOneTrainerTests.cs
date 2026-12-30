using System.Text.Json;

namespace PteFloatingSentence.Core.Tests;

[TestClass]
public class PhaseOneTrainerTests
{
    private static readonly DateOnly Today = new(2026, 12, 31);
    private static readonly WritingMistake Error = new(new(2026,12,31,10,0,0,TimeSpan.Zero),
        WritingPracticeMode.Translate, WritingIssueType.Grammar, WritingSkillTag.Tense, "deploy", "deployed",
        "Past simple", "Source", "Yesterday we deploy the fix.", "Yesterday we deployed the fix.");

    [TestMethod]
    public void GroupsAndFiltersWithoutWeakPointThreshold()
    {
        var history = new WritingHistory { Mistakes = [Error] };
        Assert.IsFalse(WritingHistoryRules.CanPracticeWeakPoints(history, Error.At));
        Assert.AreEqual(Error, MistakeTrainer.Select(history, Today, 1).Single().Latest);
        history = history with { Mistakes = [Error, Error with { Original = " DEPLOY " },
            Error with { Suggestion = "Deploy!" }, Error with { Answer = "", Original = "a" },
            Error with { Original = "fix", Suggestion = "patch", At = Error.At.AddHours(1) }] };
        var groups = MistakeTrainer.Select(history, Today, 5);
        Assert.AreEqual(2, groups.Count);
        Assert.AreEqual(2, groups[0].Count);
        Assert.AreEqual(MistakeTrainer.Key(Error), MistakeTrainer.Key(Error with { Original = " DEPLOY " }));
        Assert.IsFalse(MistakeTrainer.Key(Error).Contains("deploy"));
    }

    [TestMethod]
    public void OldHistoryAndNewMistakesSurviveRoundTrip()
    {
        var history = JsonSerializer.Deserialize<WritingHistory>("{}")!;
        Assert.AreEqual(0, history.TrainerReviews.Count);
        var review = new TrainerReview(Guid.NewGuid(), MistakeTrainer.Key(Error), Today, TrainerOutcome.Transferred)
            { At = Error.At.AddMinutes(1) };
        history = history with { Mistakes = [Error], TrainerReviews = [review, review, review with { GroupKey = "gone", AttemptId = Guid.NewGuid() }] };
        history = WritingHistoryRules.Normalize(JsonSerializer.Deserialize<WritingHistory>(JsonSerializer.Serialize(history)));
        Assert.AreEqual(review, history.TrainerReviews.Single());
        Assert.AreEqual(0, MistakeTrainer.Select(history, Today.AddDays(2), 1).Count);
        Assert.AreEqual(1, MistakeTrainer.Select(history, Today.AddDays(3), 1).Count);
        history = history with { Mistakes = [Error, Error with { At = Error.At.AddHours(1) }] };
        Assert.AreEqual(1, MistakeTrainer.Select(history, Today, 1).Count);
        Assert.AreEqual(0, WritingHistoryRules.ClearMistakes(history).TrainerReviews.Count);
    }

    [TestMethod]
    public void OnlyUniqueVerifiedReplacementAllowsAutomaticCheck()
    {
        Assert.AreEqual("Yesterday we ___ the fix. (deploy)", new MistakeTrainer(Error).Prompt);
        foreach (var error in new[] {
            Error with { Answer = "deploy deploy", Corrected = "deployed deploy" },
            Error with { Answer = "redeploy", Corrected = "redeployed" },
            Error with { Corrected = "Yesterday we deployed two fixes." },
            Error with { Answer = Error.Answer.PadRight(400), Corrected = Error.Corrected.PadRight(400) } })
            Assert.AreEqual("Compare", new MistakeTrainer(error).ActionLabel);
    }

    [TestMethod]
    public void TransferUsesAnotherVerb()
    {
        Assert.AreEqual(TransferExamples.PastSimple, TransferExamples.For(Error));
        Assert.IsNull(TransferExamples.For(Error with { Original = "go", Suggestion = "will go" }));
        var attempt = new MistakeTrainer(Error);
        attempt.Submit(" ");
        Assert.IsFalse(attempt.Reviewing);
        attempt.Submit("deployed");
        Assert.AreEqual(TrainerOutcome.Recalled, attempt.Outcome);
        attempt.StartTransfer();
        attempt.Submit("tested");
        Assert.AreEqual(TrainerOutcome.Transferred, attempt.Outcome);
        StringAssert.Contains(attempt.Feedback, "Yesterday we tested the update.");
    }

    [TestMethod]
    public void RevealCannotBecomeTransferAndOpenAnswersAreSelfChecked()
    {
        var attempt = new MistakeTrainer(Error);
        attempt.Reveal();
        attempt.StartTransfer();
        attempt.Reveal();
        attempt.Submit("tested");
        Assert.AreEqual(TrainerOutcome.Revealed, attempt.Outcome);
        var open = new MistakeTrainer(Error with { Original = "go", Suggestion = "will go" });
        open.Submit("My rewrite");
        open.StartTransfer();
        open.Submit("A new sentence.");
        Assert.AreEqual(TrainerOutcome.SelfChecked, open.Outcome);
    }
}
