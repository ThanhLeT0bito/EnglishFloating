using Avalonia.Controls;
using Avalonia.Input;
using PteFloatingSentence.Core;

namespace PteFloatingSentence.Mac.Tests;

public sealed partial class SentenceWindowRenderTests
{
    [TestMethod]
    public void PhaseOneCards_ReviewTodayEndsAfterOneRetryAndKeepsLaterFloatingReview()
    {
        var id = Guid.NewGuid();
        var controller = new MacAppController(AppSettings.Default with
        {
            CustomFlashcardDecks = [new(id, "Words", [new(Guid.NewGuid(), "lasting", "lasting", null, "durable", "A lasting change.")])],
            ActiveFlashcardDeckKey = FlashcardRules.CustomDeckKey(id)
        }, _ => {});
        var page = new FlashcardSettingsPage(controller);
        var window = new Window { Content = page, Width = 800, Height = 650 };
        window.Show();
        try
        {
            FlashClick(page, "Review today");
            for (int i = 0; i < 2; i++)
            {
                SendKey(window, PhysicalKey.Space);
                FlashClick(page, "Again");
            }
            Assert.IsTrue(Visible<Button>(page).Any(b => Equals(b.Content, "Review today")));
            var floating = new FloatingFlashcardSession(controller);
            floating.Flip();
            floating.Rate(FlashcardRating.Hard);
            FlashClick(page, "Save changes");
            Assert.AreEqual(FlashcardRating.Hard, controller.Settings.FlashcardProgress.Single().LastRating);
            Assert.IsTrue(Visible<TextBlock>(page).Any(t => t.Text?.Contains("All caught up") == true));
        }
        finally { window.Close(); }
    }

    [TestMethod]
    public void PhaseOneCards_RevealSavesAgainImmediately()
    {
        WithFlashcardPage(true, (window, page, _, controller) =>
        {
            FlashClick(page, "✓ Check words");
            FlashClick(page, "◉");
            FlashClick(page, "Save changes");
            var progress = controller.Settings.FlashcardProgress.Single();
            Assert.AreEqual(FlashcardRating.Again, progress.LastRating);
            Assert.AreEqual(1, progress.ReviewCount);
        });
    }

    [TestMethod]
    public void PhaseOneCards_StartReviewAfterFloatingRatingUsesLatestDueDate()
    {
        var id = Guid.NewGuid();
        var controller = new MacAppController(AppSettings.Default with
        {
            CustomFlashcardDecks = [new(id, "Words", [new(Guid.NewGuid(), "lasting", "lasting", null, "durable", "A lasting change.")])],
            ActiveFlashcardDeckKey = FlashcardRules.CustomDeckKey(id)
        }, _ => {});
        var page = new FlashcardSettingsPage(controller);
        var window = new Window { Content = page, Width = 800, Height = 650 };
        window.Show();
        try
        {
            FlashClick(page, "Start Studying");
            FlashClick(page, "Exit Study (Esc)");
            var floating = new FloatingFlashcardSession(controller);
            floating.Flip();
            floating.Rate(FlashcardRating.Remembered);
            FlashClick(page, "Review today");
            Assert.IsTrue(Visible<TextBlock>(page).Any(t => t.Text?.Contains("All caught up") == true));
        }
        finally { window.Close(); }
    }
}

[TestClass]
public sealed class PhaseOneCardsTests
{
    [TestMethod]
    public void AgainMovesBehindUnseenCards()
    {
        var id = Guid.NewGuid();
        var deck = FlashcardRules.CustomDeckKey(id);
        var controller = new MacAppController(AppSettings.Default with
        {
            CustomFlashcardDecks = [new(id, "Words", [
                new(Guid.NewGuid(), "one", "one", null, "first", "one book"),
                new(Guid.NewGuid(), "two", "two", null, "second", "two books")])],
            ActiveFlashcardDeckKey = deck
        }, _ => {});
        var cards = FlashcardDeckProjection.GetDeckCards(controller.Settings, deck);
        var queue = DueCards.Build(controller.Settings, cards, DateOnly.FromDateTime(DateTime.Now));
        var session = new FloatingFlashcardSession(controller, queue);
        var first = session.CurrentCard!.CardKey;
        session.Flip();
        session.Rate(FlashcardRating.Again);
        Assert.AreNotEqual(first, session.CurrentCard!.CardKey);
        session.Flip();
        session.Rate(FlashcardRating.Remembered);
        Assert.AreEqual(first, session.CurrentCard!.CardKey);
    }
}
