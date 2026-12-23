using PteFloatingSentence.Core.Pte;

namespace PteFloatingSentence.Core.Tests;

[TestClass]
public class CatalogTests
{
    [TestMethod]
    public void SeedsAreUniqueAndComplete()
    {
        Assert.AreEqual(6, Catalog.Seeds.Select(p => p.Id).Distinct().Count());
        foreach (var p in Catalog.Seeds)
        {
            Assert.AreEqual(0, Catalog.Validate(p).Length, p.Title);
            Assert.IsTrue(p.WordCount is >= 120 and <= 220, $"{p.Title} {p.WordCount}");
            Assert.AreEqual(3, p.Ideas.Length);
        }
    }

    [TestMethod]
    public void RejectsBrokenReferencesAndOversizedText()
    {
        var p = Catalog.Seeds[0];
        Assert.IsTrue(Catalog.Validate(p with { Sentences = [..p.Sentences,p.Sentences[0]] }).Any());
        Assert.IsTrue(Catalog.Validate(p with { Ideas = [p.Ideas[0] with { SentenceId = "missing" }] }).Any());
        Passage Extend(int n) => p with { Sentences = [..p.Sentences, new("extra",string.Join(" ", Enumerable.Repeat("word", n-p.WordCount)),Role.Example)] };
        Assert.AreEqual(0, Catalog.Validate(Extend(300)).Length);
        Assert.IsTrue(Catalog.Validate(Extend(301)).Any());
    }
}
