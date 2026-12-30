namespace PteFloatingSentence.Core.Tests;

[TestClass]
public sealed class PhaseOneCardsTests
{
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void SelectOnlyActiveAndReady_DueFirstThenThreeUnscheduled(bool custom)
    {
        var today = new DateOnly(2027, 1, 1);
        var id = Guid.NewGuid();
        var cards = Enumerable.Range(0, 9).Select(i => new CustomVocabularyCard(Guid.NewGuid(),
            $"word{i}", $"word{i}", null, i == 8 ? "" : "meaning", "example")).ToArray();
        var vocabulary = cards.Select(c => new VocabularyItem(c.Id, c.Phrase, c.NormalizedPhrase,
            Meaning: c.Meaning, Example: c.Example, Status: VocabularyStatus.Ready)).ToArray();
        var settings = AppSettings.Default with
        {
            CustomFlashcardDecks = [new(id, "Custom", cards)],
            StudyLists = [new(id, "List", 0, [new(Guid.NewGuid(), "Sentence", false, vocabulary)])]
        };
        var deck = custom ? FlashcardRules.CustomDeckKey(id) : FlashcardRules.StudyListDeckKey(id);
        string Key(int i) => custom ? FlashcardRules.CustomCardKey(id, cards[i].Id) : FlashcardRules.StudyListCardKey(id, cards[i].NormalizedPhrase);
        FlashcardProgress Due(int i, int days) => new(Key(i), FlashcardLearningState.Learning, 1, 0,
            FlashcardRating.Hard, null, i == 7, new(0, today.AddDays(days)));
        settings = settings with { FlashcardProgress = [Due(0, -1), Due(1, 0), Due(2, 1), Due(7, -2), Due(8, -3)] };
        var pool = FlashcardDeckProjection.GetDeckCards(settings, deck, includeUnavailable: true);
        var selection = DueCards.Select(settings, pool.Concat(pool), today, 50);
        Assert.AreEqual(5, selection.Count);
        Assert.AreEqual(Key(0), selection[0]);
        Assert.AreEqual(Key(1), selection[1]);
        Assert.AreEqual(3, selection.Skip(2).Intersect(Enumerable.Range(3, 4).Select(Key)).Count());
        Assert.AreEqual(0, DueCards.Select(settings, pool, today, -1).Count);
        var review = DueCards.Build(settings, pool, today);
        Assert.AreEqual(2, review.DueCount);
        Assert.AreEqual(3, review.UnscheduledCount);
        review.Complete(Key(0), FlashcardRating.Again);
        Assert.AreEqual(Key(0), review.Keys.Last());
        review.Complete(Key(0), FlashcardRating.Again);
        Assert.IsFalse(review.Keys.Contains(Key(0)));
    }

    [TestMethod]
    public void SavingDoneFromOlderDraftRetainsNewerRating()
    {
        var stamp = new DateTimeOffset(DateTime.Today.AddHours(12));
        var original = FlashcardRules.ApplyRating(AppSettings.Default, "key", FlashcardRating.Hard, stamp);
        var latest = FlashcardRules.ApplyRating(original, "key", FlashcardRating.Again, stamp.AddMinutes(1));
        var draft = FlashcardRules.SetMarkedDone(original, "key", true, stamp.AddMinutes(2));
        var merged = SettingsUpdateMerger.MergeEditableFields(latest, draft).FlashcardProgress.Single();
        Assert.AreEqual(latest.FlashcardProgress.Single().Schedule, merged.Schedule);
        Assert.IsTrue(merged.IsMarkedDone);
        Assert.AreEqual(2, merged.ReviewCount);
    }
}
