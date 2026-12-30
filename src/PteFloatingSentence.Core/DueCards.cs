namespace PteFloatingSentence.Core;

public static class DueCards
{
    public static IReadOnlyList<string> Select(AppSettings settings,
        IEnumerable<FlashcardItem> cards, DateOnly today, int limit) =>
        Build(settings, cards, today).Keys.Take(Math.Max(0, limit)).ToArray();

    public static CardReviewQueue Build(AppSettings settings, IEnumerable<FlashcardItem> cards, DateOnly today)
    {
        var progress = FlashcardRules.NormalizeProgress(settings.FlashcardProgress).ToDictionary(p => p.CardKey);
        var pool = cards.Where(c => c.IsReady && !c.IsMarkedDone)
            .Select(c => c.CardKey).Distinct(StringComparer.Ordinal)
            .Where(k => progress.GetValueOrDefault(k)?.IsMarkedDone != true)
            .Select(k => (Key: k, Due: progress.GetValueOrDefault(k)?.Schedule?.Due))
            .OrderBy(c => c.Due).ThenBy(c => c.Key, StringComparer.Ordinal).ToArray();
        var due = pool.Where(c => c.Due <= today).Select(c => c.Key).ToArray();
        var extra = pool.Where(c => c.Due is null).Take(3).Select(c => c.Key).ToArray();
        return new(due, extra, pool.FirstOrDefault(c => c.Due > today).Due);
    }

    public static string NextReview(AppSettings settings, FlashcardItem card)
    {
        var schedule = settings.FlashcardProgress.FirstOrDefault(p => p.CardKey == card.CardKey)?.Schedule;
        return schedule is null ? "" : $"{card.Phrase} · Next review {schedule.Due:yyyy-MM-dd}";
    }
}

public sealed class CardReviewQueue
{
    private readonly HashSet<string> _retried = [];
    private readonly List<string> _keys;
    public IReadOnlyList<string> Keys => _keys;
    public int DueCount { get; }
    public int UnscheduledCount { get; }
    public string Summary { get; }

    internal CardReviewQueue(string[] due, string[] extra, DateOnly? next)
    {
        _keys = [.. due, .. extra];
        DueCount = due.Length;
        UnscheduledCount = extra.Length;
        Summary = $"Due today {DueCount} · Unscheduled {UnscheduledCount}";
        if (_keys.Count == 0)
            Summary += " · All caught up" + (next is null ? "" : $" · Next review {next:yyyy-MM-dd}");
    }

    public void Complete(string key, FlashcardRating? rating)
    {
        if (_keys.Remove(key) && rating == FlashcardRating.Again && _retried.Add(key))
            _keys.Add(key);
    }

    public IReadOnlyList<FlashcardItem> Remaining(IEnumerable<FlashcardItem> cards)
    {
        var available = cards.Where(c => c.IsReady && !c.IsMarkedDone).ToDictionary(c => c.CardKey);
        _keys.RemoveAll(key => !available.ContainsKey(key));
        return _keys.Select(key => available[key]).ToArray();
    }
}
