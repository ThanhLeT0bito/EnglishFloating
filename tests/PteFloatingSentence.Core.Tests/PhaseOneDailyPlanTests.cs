using PteFloatingSentence.Core;

namespace PteFloatingSentence.Core.Tests;

[TestClass]
public class PhaseOneDailyPlanTests
{
    private readonly DateOnly _today = new(2026, 12, 31);

    [TestMethod]
    public void BudgetScalesWithoutPaddingSparseLists()
    {
        foreach (int minutes in new[] { 5, 10, 20, 30 })
        {
            int n = minutes / 5;
            Assert.AreEqual(new DailyBudget(3*n, n, n), DailyBudget.For(minutes));
            var session = DailyPlan.Build(new(), new(), _today, minutes);
            Assert.AreEqual(DailyKind.Sample, session.Items.Single().Kind);
        }
    }

    [TestMethod]
    public void SelectsActiveSentencesAndReadyCardsWithoutCopyingText()
    {
        var list = new StudyList(Guid.NewGuid(), "A", 0, [new(Guid.NewGuid(), "A private sentence.")]);
        var deck = new CustomFlashcardDeck(Guid.NewGuid(), "B",
            [new(Guid.NewGuid(), "test", "test", null, "a trial", "a trial run")]);
        var settings = new AppSettings { ActiveListId = list.Id, StudyLists = [list], CustomFlashcardDecks = [deck] };
        var session = DailyPlan.Build(settings, new(), _today, 5);
        CollectionAssert.AreEqual(new[] { DailyKind.Card, DailyKind.Dictation }, session.Items.Select(i => i.Kind).ToArray());
        Assert.AreEqual(list.Sentences[0].Id.ToString(), session.Items.Last().SourceKey);
        Assert.IsFalse(System.Text.Json.JsonSerializer.Serialize(session).Contains("private"));
    }

    [TestMethod]
    public void AgainRequeuesExactlyOnceAndSkipsNeverCountAsCorrect()
    {
        var card = new DailyItem(Guid.NewGuid(), DailyKind.Card, "key");
        var session = new DailySession(_today, 5, [card]);
        var retry = session.Advance(DailyResult.Again);
        Assert.AreEqual(2, retry.Items.Count);
        Assert.AreNotEqual(card.AttemptId, retry.Current!.AttemptId);
        var done = retry.Advance(DailyResult.Again);
        Assert.IsNull(done.Current);
        Assert.AreEqual(2, done.Results.Count);
        Assert.AreEqual(1, retry.Advance(DailyResult.Skipped).Results.Count(r => r == DailyResult.Skipped));
    }
}
