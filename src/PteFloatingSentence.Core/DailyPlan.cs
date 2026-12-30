namespace PteFloatingSentence.Core;

public sealed record DailyBudget(int Cards, int Mistakes, int Sentences)
{
    public static DailyBudget For(int minutes) => minutes switch
    {
        5 => new(3, 1, 1), 10 => new(6, 2, 2),
        20 => new(12, 4, 4), 30 => new(18, 6, 6),
        _ => throw new ArgumentOutOfRangeException(nameof(minutes))
    };
}

public static class DailyPlan
{
    public static IEnumerable<FlashcardItem> Cards(AppSettings settings) =>
        FlashcardDeckProjection.GetDeckSummaries(settings)
            .SelectMany(deck => FlashcardDeckProjection.GetDeckCards(settings, deck.DeckKey))
            .Where(c => c.IsReady && !c.IsMarkedDone);

    public static IEnumerable<StudySentence> Sentences(AppSettings settings) =>
        settings.StudyLists.FirstOrDefault(l => l.Id == settings.ActiveListId)?.Sentences
            .Where(s => !string.IsNullOrWhiteSpace(s.Text)).DistinctBy(s => s.Id) ?? [];

    public static DailySession Build(AppSettings settings, WritingHistory history, DateOnly today, int minutes)
    {
        var budget = DailyBudget.For(minutes);
        var items = new List<DailyItem>();
        foreach (string key in DueCards.Select(settings, Cards(settings), today, budget.Cards))
            items.Add(new(Guid.NewGuid(), DailyKind.Card, key));
        foreach (var group in MistakeTrainer.Select(history, today, budget.Mistakes))
            items.Add(new(Guid.NewGuid(), DailyKind.Mistake, MistakeTrainer.Key(group.Latest)));
        var sentences = Sentences(settings).ToArray();
        // A stable daily rotation gives longer lists a chance without reshuffling an active session.
        if (sentences.Length > 0)
        {
            int start = today.DayNumber % sentences.Length;
            for (int i = 0; i < Math.Min(sentences.Length, budget.Sentences); i++)
                items.Add(new(Guid.NewGuid(), DailyKind.Dictation, sentences[(start + i) % sentences.Length].Id.ToString()));
        }
        if (items.Count == 0) items.Add(new(Guid.NewGuid(), DailyKind.Sample, "past-simple"));
        return new(today, minutes, items);
    }
}
