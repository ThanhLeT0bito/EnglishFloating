using PteFloatingSentence.Core;
using PteFloatingSentence.Windows;

namespace PteFloatingSentence.Mac.Tests;

[TestClass]
public sealed class ShadowingReviewTests
{
    [TestMethod]
    public void PagesOlderScoresAndLessFrequentWordsAndReturnsToSelectedPage()
    {
        var history = new ShadowingHistory();
        var now = DateTimeOffset.UtcNow;
        foreach (var word in new[] { "first", "second", "third", "fourth", "fifth", "sixth" })
        {
            history.Save(Guid.NewGuid(), word, new(82, 86, 81, 100, [new(word, 50, "None")]), now);
            now = now.AddMinutes(1);
        }
        var review = new ShadowingReview(history);
        DailyScreen Open(string label) => review.Choose(label, false);
        var recent = Open("Score history");
        StringAssert.Contains(recent.Body, "Average 82/100");
        StringAssert.Contains(recent.Body, "sixth");
        Assert.IsFalse(recent.Body.Contains("first"));
        StringAssert.Contains(Open("Older").Body, "first");
        Assert.AreEqual(recent.Body, Open("Newer").Body);
        var words = Open("Weak words");
        CollectionAssert.Contains(words.Commands, "More words");
        var more = Open("More words");
        CollectionAssert.Contains(more.Commands, "Practice first");
        CollectionAssert.DoesNotContain(Open("Practice first").Commands, "Listen");
        Assert.AreEqual("first", review.Word);
        Assert.AreEqual(more.Body, Open("Weak words").Body);
        Assert.AreEqual(words.Body, Open("Previous words").Body);
    }

    [TestMethod]
    public void CorruptHistoryCanOnlyBeDeletedAfterConfirmation()
    {
        var path = Path.GetTempFileName();
        try
        {
            var review = new ShadowingReview(new(path));
            DailyScreen Open(string label) => review.Choose(label, true);
            StringAssert.Contains(Open("Score history").Body, "Could not access");
            Open("Clear history");
            Open("Cancel");
            Open("Confirm clear");
            Assert.IsTrue(File.Exists(path));
            Open("Clear history");
            StringAssert.Contains(Open("Confirm clear").Body, "No scores");
            Assert.IsFalse(File.Exists(path));
        }
        finally { File.Delete(path); }
    }
}
