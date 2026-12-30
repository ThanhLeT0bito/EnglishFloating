using System.Text.Json;

namespace PteFloatingSentence.Core.Tests;

[TestClass]
public sealed class PhaseOneScheduleTests
{
    [TestMethod]
    public void RememberedDoesNotJumpTwoStepsOnSameDay()
    {
        var today = new DateOnly(2026, 12, 31);
        var first = ReviewSchedule.Next(null, FlashcardRating.Remembered, today);
        Assert.AreEqual(new DateOnly(2027, 1, 1), first.Due);
        Assert.AreEqual(first, ReviewSchedule.Next(first, FlashcardRating.Remembered, today));
        Assert.AreEqual(today.AddDays(4),
            ReviewSchedule.Next(first, FlashcardRating.Remembered, first.Due).Due);
    }

    [TestMethod]
    public void IntervalsCapAtThirtyAndResetAfterHardOrAgain()
    {
        var day = new DateOnly(2028, 2, 28);
        ReviewSchedule? schedule = null;
        foreach (var days in new[] { 1, 3, 7, 14, 30, 30 })
        {
            schedule = ReviewSchedule.Next(schedule, FlashcardRating.Remembered, day);
            Assert.AreEqual(day.AddDays(days), schedule.Due);
            day = schedule.Due;
        }
        var hard = ReviewSchedule.Next(schedule, FlashcardRating.Hard, day);
        Assert.AreEqual(day.AddDays(1), hard.Due);
        var again = ReviewSchedule.Next(hard, FlashcardRating.Again, day);
        Assert.AreEqual(day, again.Due);
        Assert.AreEqual(day.AddDays(1), ReviewSchedule.Next(again, FlashcardRating.Remembered, day).Due);
    }

    [TestMethod]
    public void LegacyProgressKeepsCountsAndDoneWhileRatingUsesLocalDay()
    {
        var old = JsonSerializer.Deserialize<FlashcardProgress>(
            """{"CardKey":"key","ReviewCount":4,"LastRating":1,"IsMarkedDone":true}""")!;
        Assert.AreEqual(4, old.ReviewCount);
        Assert.AreEqual(FlashcardRating.Hard, old.LastRating);
        Assert.IsTrue(old.IsMarkedDone);
        Assert.IsNull(old.Schedule);
        var stamp = new DateTimeOffset(2028, 2, 29, 0, 1, 0, TimeSpan.FromHours(14));
        var rated = FlashcardRules.ApplyRating(old, FlashcardRating.Again, stamp);
        Assert.AreEqual(stamp, rated.LastReviewedAt);
        Assert.AreEqual(DateOnly.FromDateTime(stamp.LocalDateTime), rated.Schedule!.Due);
        Assert.AreEqual(rated, FlashcardRules.ApplyRating(old, FlashcardRating.Again, stamp.ToUniversalTime()));
        var settings = AppSettings.Default with { FlashcardProgress = [rated] };
        var undone = FlashcardRules.SetMarkedDone(settings, old.CardKey, false, stamp.AddDays(1));
        Assert.AreEqual(rated.Schedule, undone.FlashcardProgress.Single().Schedule);
        Assert.AreEqual(rated, JsonSerializer.Deserialize<FlashcardProgress>(JsonSerializer.Serialize(rated)));
    }
}
