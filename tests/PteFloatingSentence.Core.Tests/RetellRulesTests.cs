using PteFloatingSentence.Core.Pte;

namespace PteFloatingSentence.Core.Tests;

[TestClass]
public class RetellRulesTests
{
    private static readonly Passage Lesson = Catalog.Seeds.Single(p => p.Id == "peer-tutoring");

    [TestMethod]
    public void ShortScriptStopsAfterTwoSentences()
    {
        Assert.AreEqual($"{Lesson.Sentences[0].Text} {Lesson.Sentences[1].Text}", RetellRules.Script(Lesson, true));
        Assert.AreEqual(Lesson.Text, RetellRules.Script(Lesson, false));
    }

    [TestMethod]
    public void HintsFadeFromSentenceStartersToKeywordsToNothing()
    {
        var keywords = RetellRules.Hint(Lesson, 1);
        StringAssert.Contains(keywords, "identify gaps");
        Assert.IsFalse(keywords.Contains("The speaker"));
        StringAssert.Contains(RetellRules.Hint(Lesson, 2), "The speaker");
        StringAssert.Contains(RetellRules.Hint(Lesson, 2), keywords);
        Assert.AreEqual("", RetellRules.Hint(Lesson, 0));
    }

    [TestMethod]
    public void FeedbackCountsWholeAliasesOnceAndIncludesOnlyIdeasHeard()
    {
        var lesson = Lesson with { Ideas = [Lesson.Ideas[2], Lesson.Ideas[0],
            Lesson.Ideas[1] with { Aliases = ["identify gaps", "find gaps"] }] };
        const string answer = "Explain a conception. FIND-GAPS, identify gaps and give feedback.";
        var clip = RetellRules.Feedback(lesson, answer, true);
        StringAssert.Contains(clip, "1/2");
        StringAssert.Contains(clip, Lesson.Ideas[0].Meaning);
        Assert.IsFalse(clip.Contains(Lesson.Ideas[2].Meaning));
        var full = RetellRules.Feedback(lesson, answer, false);
        StringAssert.Contains(full, "2/3");
        StringAssert.Contains(full, Lesson.Ideas[2].Meaning);
    }

    [TestMethod]
    public void CountsOnlyInteriorPausesOfAtLeastOneSecond()
    {
        Assert.AreEqual(2, RetellRules.LongPauses(Audio(-1200, 200, -980, 200, -1000, 200, -1800, 200, -1200)));
    }

    [TestMethod]
    public void IgnoresSilenceAndBriefNoiseBursts()
    {
        Assert.AreEqual(0, RetellRules.LongPauses([]));
        Assert.AreEqual(0, RetellRules.LongPauses(new byte[96000]));
        Assert.AreEqual(0, RetellRules.LongPauses(Audio(40, -1100, 40)));
        Assert.AreEqual(1, RetellRules.LongPauses(Audio(200, -700, 40, -700, 200)));
    }

    // Positive durations are voice, negative durations are quiet background noise.
    private static byte[] Audio(params int[] milliseconds)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        foreach (var duration in milliseconds)
        {
            var amplitude = duration > 0 ? 2000 : 30;
            for (var i = 0; i < Math.Abs(duration) * 16; i++)
                writer.Write((short)(i % 2 == 0 ? amplitude : -amplitude));
        }
        return stream.ToArray();
    }
}
