using PteFloatingSentence.Core.Pte;

namespace PteFloatingSentence.Core.Tests;

[TestClass]
public class FoundationRulesTests
{
    private static readonly Passage Trees = Catalog.Seeds.Single(p => p.Id == "urban-trees");

    [TestMethod]
    public void SelectingAnExampleLeavesTheWateringIdeaMissing()
    {
        Assert.AreEqual(Role.Example, Trees.Sentences.Single(s => s.Id == "s3").Role);
        CollectionAssert.AreEqual(new[] { "s6" }, FoundationRules.Missing(Trees, ["s1", "s2", "s3"]));
        Assert.AreEqual(0, FoundationRules.Missing(Trees, ["s6", "s2", "s1"]).Length);
    }

    [TestMethod]
    public void ReportsEachSourceOnlyOnceForMultipleIdeas()
    {
        var passage = Trees with { Ideas = [.. Trees.Ideas, Trees.Ideas[0] with { Id = "i4" }] };
        CollectionAssert.AreEqual(new[] { "s1", "s6" }, FoundationRules.Missing(passage, ["s2", "i1"]));
    }

    [TestMethod]
    [DataRow("The (SUMMER   \t heat)!", true)]
    [DataRow("summer-heat", true)]
    [DataRow("summer extreme heat", false)]
    [DataRow("midsummer heat", false)]
    [DataRow("summer heating", false)]
    [DataRow("heat", false)]
    [DataRow("", false)]
    public void RequiresACompleteAlias(string text, bool expected)
    {
        Assert.AreEqual(expected, FoundationRules.Match(Trees.Ideas[0], text));
    }

    [TestMethod]
    public void AcceptsAlternateAliasesAsWholeWords()
    {
        var idea = Trees.Ideas[0] with { Aliases = ["summer heat", "heat"] };
        Assert.IsTrue(FoundationRules.Match(idea, "Heat!"));
        Assert.IsFalse(FoundationRules.Match(idea, "theater"));
    }
}
