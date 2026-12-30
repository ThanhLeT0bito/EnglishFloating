using PteFloatingSentence.Core;

namespace PteFloatingSentence.Core.Tests;

[TestClass]
public sealed class EnglishReflexTests
{
    [TestMethod]
    public void TwoRoundsCoverSixSituationsBeforeRepeating()
    {
        var date = new DateOnly(2026, 12, 31);
        var first = EnglishReflex.Round(date, 0);
        var second = EnglishReflex.Round(date, 1);
        Assert.AreEqual(3, first.Count);
        Assert.AreEqual(3, second.Count);
        Assert.AreEqual(6, first.Concat(second).Select(p => p.Topic).Distinct().Count());
        CollectionAssert.AreEqual(first.ToArray(), EnglishReflex.Round(date, 2).ToArray());
        Assert.AreNotEqual(first[0], EnglishReflex.Round(date.AddDays(1), 0)[0]);
        foreach (var prompt in first.Concat(second))
        {
            Assert.IsTrue(new[] { prompt.Cue, prompt.Goal, prompt.Vietnamese, prompt.Short, prompt.Polite }
                .All(s => !string.IsNullOrWhiteSpace(s)));
            Assert.AreNotEqual(prompt.Short, prompt.Polite);
            Assert.AreEqual(3, prompt.Phrases.Count);
            Assert.IsTrue(prompt.Phrases.All(s => s.Trim() == s && s.Length > 0));
            Assert.AreEqual(prompt.Polite, string.Join(" ", prompt.Phrases));
        }
    }
}
