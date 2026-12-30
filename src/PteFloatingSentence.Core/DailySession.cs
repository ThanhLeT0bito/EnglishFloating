using System.Text.Json.Serialization;

namespace PteFloatingSentence.Core;

public enum DailyKind { Card, Mistake, Dictation, Sample }
public enum DailyResult { Skipped, Again, Hard, Remembered, Correction, Transfer, SelfCheck, Listening, RetryListening, WithHints, Sample }
public sealed record DailyItem(Guid AttemptId, DailyKind Kind, string SourceKey);

public sealed record DailySession(DateOnly Day, int Minutes, IReadOnlyList<DailyItem> Items)
{
    public bool AnswerSeen { get; init; }
    public IReadOnlyList<DailyResult> Results { get; init; } = [];
    [JsonIgnore] public int Cursor => Results.Count;
    [JsonIgnore] public DailyItem? Current => Cursor < Items.Count ? Items[Cursor] : null;

    public DailySession Advance(DailyResult result)
    {
        if (Current is not { } item) return this;
        var repeat = result == DailyResult.Again && item.Kind == DailyKind.Card &&
            !Items.Take(Cursor).Any(i => i.Kind == item.Kind && i.SourceKey == item.SourceKey);
        return this with
        {
            AnswerSeen = false,
            Items = repeat ? [.. Items, item with { AttemptId = Guid.NewGuid() }] : Items,
            Results = [.. Results, result]
        };
    }
}
