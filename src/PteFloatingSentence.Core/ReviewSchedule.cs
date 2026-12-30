namespace PteFloatingSentence.Core;

public sealed record ReviewSchedule(int Level, DateOnly Due)
{
    private static readonly int[] Days = [1, 3, 7, 14, 30];
    public static ReviewSchedule Next(ReviewSchedule? old, FlashcardRating rating, DateOnly today)
    {
        if (rating == FlashcardRating.Again) return new(-1, today);
        if (rating == FlashcardRating.Hard) return new(-1, today.AddDays(1));
        if (old is not null && old.Due > today) return old;
        int level = Math.Clamp(old?.Level ?? -1, -1, Days.Length - 2) + 1;
        return new(level, today.AddDays(Days[level]));
    }
}
