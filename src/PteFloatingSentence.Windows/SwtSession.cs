using PteFloatingSentence.Core.Pte;

namespace PteFloatingSentence.Windows;

public sealed class SwtSession(Attempt draft, TimeProvider clock)
{
    private readonly DateTimeOffset? deadline = draft.Mode == "timed"
        ? draft.StartedUtc.AddMinutes(10)
        : null;

    public Attempt Current { get; private set; } = draft;

    public TimeSpan Remaining
    {
        get
        {
            if (deadline is not { } end) return TimeSpan.MaxValue;
            var remaining = end - (Current.SubmittedUtc ?? clock.GetUtcNow());
            return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
        }
    }

    public bool Expired => Remaining == TimeSpan.Zero;

    public bool Edit(string answer)
    {
        var now = clock.GetUtcNow();
        if (Current.SubmittedUtc != null || now >= deadline) return false;

        Current = Current with { Answer = answer, UpdatedUtc = now };
        return true;
    }

    public Attempt Submit()
    {
        if (Current.SubmittedUtc != null) return Current;

        var now = clock.GetUtcNow();
        var timedOut = now >= deadline;
        Current = Current with
        {
            SubmittedUtc = timedOut ? deadline : now,
            TimedOut = timedOut
        };
        return Current;
    }
}
