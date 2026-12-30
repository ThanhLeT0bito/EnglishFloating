using PteFloatingSentence.Core;

namespace PteFloatingSentence.Mac.Tests;

[TestClass]
public sealed class FlashcardWindowTests
{
    [TestMethod]
    public void RatingRequiresFlip_AndPersistsBeforeMovingToNextCard()
    {
        var controller = Controller();
        var session = new FloatingFlashcardSession(controller);
        var firstKey = session.CurrentCard!.CardKey;
        session.Rate(FlashcardRating.Remembered);
        Assert.AreEqual(0, controller.Settings.FlashcardProgress.Count);
        session.Flip();
        Assert.IsTrue(session.IsShowingBack);
        session.Rate(FlashcardRating.Remembered);
        Assert.IsFalse(session.IsShowingBack);
        Assert.AreNotEqual(firstKey, session.CurrentCard!.CardKey);
        Assert.AreEqual(FlashcardLearningState.Remembered, controller.Settings.FlashcardProgress.Single().State);
    }

    [TestMethod]
    public void MarkDone_RemovesOnlyCurrentCardFromActiveDeck()
    {
        var controller = Controller();
        var session = new FloatingFlashcardSession(controller);
        var key = session.CurrentCard!.CardKey;
        session.MarkDone();
        Assert.AreEqual(1, session.CardCount);
        Assert.AreNotEqual(key, session.CurrentCard!.CardKey);
        Assert.IsTrue(controller.Settings.FlashcardProgress.Single().IsMarkedDone);
    }

    [TestMethod]
    public void MissingDeck_FallsBackToReadyDeck_AndRefreshPreservesCardFace()
    {
        var controller = Controller();
        var session = new FloatingFlashcardSession(controller);
        Assert.AreEqual("Custom", session.DeckName);
        session.Flip();
        session.Refresh();
        Assert.IsTrue(session.IsShowingBack);
    }

    private static MacAppController Controller()
    {
        var deck = new CustomFlashcardDeck(Guid.NewGuid(), "Custom",
            [new(Guid.NewGuid(), "one", "one", null, "The first number.", "I have one book."),
             new(Guid.NewGuid(), "two", "two", null, "The second number.", "I have two books.")]);
        return new MacAppController(AppSettings.Default with { CustomFlashcardDecks = [deck], ActiveFlashcardDeckKey = "missing" }, _ => { });
    }
}
