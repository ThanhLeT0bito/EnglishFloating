using PteFloatingSentence.Core;

namespace PteFloatingSentence.Windows.Tests;

[TestClass]
[DoNotParallelize]
public sealed class PhaseOneCardsTests
{
    [STATestMethod]
    public void AgainTwiceEndsReviewWithoutBreakingFreeStudy()
    {
        var id = Guid.NewGuid();
        var settings = AppSettings.Default with
        {
            CustomFlashcardDecks = [new(id, "Words", [new(Guid.NewGuid(), "lasting", "lasting", null, "durable", "A lasting change.")])],
            ActiveFlashcardDeckKey = FlashcardRules.CustomDeckKey(id)
        };
        using var page = new FlashcardsPage();
        page.LoadSettings(settings, updated => settings = updated);
        page.StartReviewToday();
        for (int i = 0; i < 2; i++)
        {
            Assert.IsTrue(page.IsStudying);
            page.FlipStudyCard();
            page.SubmitStudyRating(FlashcardRating.Again);
            page.SubmitStudyRating(FlashcardRating.Again);
        }
        Assert.IsFalse(page.IsStudying);
        Assert.AreEqual(2, settings.FlashcardProgress.Single().ReviewCount);
        page.StartInPageStudy();
        Assert.IsTrue(page.IsStudying);
    }

    [STATestMethod]
    public void FloatingRatingShowsItsSavedReviewDate()
    {
        var id = Guid.NewGuid();
        var settings = AppSettings.Default with
        {
            CustomFlashcardDecks = [new(id, "Words", [new(Guid.NewGuid(), "lasting", "lasting", null, "durable", "A lasting change.")])]
        };
        var cards = FlashcardDeckProjection.GetDeckCards(settings, FlashcardRules.CustomDeckKey(id));
        var window = new FloatingFlashcardWindow();
        try
        {
            window.SetDeck("Words", cards);
            window.CardRated += (_, args) =>
            {
                settings = FlashcardRules.ApplyRating(settings, args.CardKey, args.Rating, DateTimeOffset.Now);
                window.SetDeck("Words", cards, settings: settings);
            };
            window.Flip();
            window.SubmitRating(FlashcardRating.Hard);
            StringAssert.Contains(window.ReviewFeedback, settings.FlashcardProgress.Single().Schedule!.Due.ToString("yyyy-MM-dd"));
        }
        finally { window.Close(); }
    }
}
