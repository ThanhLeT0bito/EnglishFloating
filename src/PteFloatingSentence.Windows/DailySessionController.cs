using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows;

public sealed class DailySessionController(DailySessionStore store, Func<AppSettings> read,
    Func<AppSettings, Task> save, WritingHistoryBook history)
{
    public DailySession? Session { get; private set; }
    public AppSettings Settings => read();
    public WritingHistoryBook History => history;
    public DateOnly Today => DateOnly.FromDateTime(history.Now.LocalDateTime);
    public bool RecoveredInvalidFile => store.RecoveredInvalidFile;
    public DailySession Preview(int minutes) => DailyPlan.Build(Settings, history.Current, Today, minutes);
    public void Start(int minutes) => Commit(Preview(minutes));

    private void Commit(DailySession next)
    {
        store.Save(next);
        Session = next;
    }

    public void MarkAnswerSeen()
    {
        if (Session is { Current: not null, AnswerSeen: false } current)
            Commit(current with { AnswerSeen = true });
    }

    public void Advance(DailyResult result) => Commit(Session!.Advance(result));

    public FlashcardItem? Card => DailyPlan.Cards(Settings).FirstOrDefault(c => c.CardKey == Session?.Current?.SourceKey);
    public string? Sentence => DailyPlan.Sentences(Settings).FirstOrDefault(s => s.Id.ToString() == Session?.Current?.SourceKey)?.Text;
    private IEnumerable<WritingMistakeGroup> Groups =>
        WritingHistoryRules.RecentMistakeGroups(history.Current, WritingHistoryRules.MaxMistakes);
    public WritingMistakeGroup? Group => Groups.FirstOrDefault(g => MistakeTrainer.Key(g.Latest) == Session?.Current?.SourceKey);

    public bool AllowExample(WritingMistakeGroup group)
    {
        var previous = Session!.Items.Take(Session.Cursor).Where(i => i.Kind == DailyKind.Mistake)
            .Select(i => i.SourceKey).ToHashSet();
        var example = TransferExamples.For(group.Latest);
        return !Session.AnswerSeen && (example is null || !Groups.Any(g => previous.Contains(MistakeTrainer.Key(g.Latest)) &&
            TransferExamples.For(g.Latest) == example));
    }

    public void FinishCorrection(TrainerReview review)
    {
        if (Session?.Current?.AttemptId != review.AttemptId) return;
        Advance(review.Outcome switch
        {
            TrainerOutcome.Transferred => DailyResult.Transfer,
            TrainerOutcome.SelfChecked => DailyResult.SelfCheck,
            _ => DailyResult.Correction
        });
    }

    // The rating or review can be durable even if saving the cursor failed.
    public async Task RecoverAsync()
    {
        Session = store.Load();
        while (Session?.Current is { } item)
        {
            if (item.Kind == DailyKind.Card &&
                Settings.FlashcardProgress.FirstOrDefault(p => p.LastDailyAttemptId == item.AttemptId)?.LastRating is { } rating)
                await RateAsync(rating);
            else if (item.Kind == DailyKind.Mistake &&
                history.Current.TrainerReviews.FirstOrDefault(r => r.AttemptId == item.AttemptId) is { } review)
                FinishCorrection(review);
            else break;
        }
    }

    public void SkipMissing()
    {
        while (Session?.Current is { } item && (item.Kind switch
        {
            DailyKind.Card => Card is null,
            DailyKind.Dictation => Sentence is null,
            DailyKind.Mistake => Group is null,
            _ => false
        })) Advance(DailyResult.Skipped);
    }

    public async Task RateAsync(FlashcardRating rating)
    {
        if (Session?.Current is not { Kind: DailyKind.Card } item) return;
        var settings = Settings;
        var existing = settings.FlashcardProgress.FirstOrDefault(p => p.CardKey == item.SourceKey);
        if (existing?.LastDailyAttemptId == item.AttemptId) rating = existing.LastRating ?? rating;
        else
        {
            if (Card is null) { Advance(DailyResult.Skipped); return; }
            var next = FlashcardRules.ApplyRating(settings, item.SourceKey, rating, history.Now);
            settings = next with { FlashcardProgress = next.FlashcardProgress.Select(p => p.CardKey == item.SourceKey
                ? p with { LastDailyAttemptId = item.AttemptId } : p).ToArray() };
        }
        await save(settings);
        if (Session?.Current?.AttemptId == item.AttemptId)
            Advance(rating switch
            {
                FlashcardRating.Again => DailyResult.Again,
                FlashcardRating.Hard => DailyResult.Hard,
                _ => DailyResult.Remembered
            });
    }
}
