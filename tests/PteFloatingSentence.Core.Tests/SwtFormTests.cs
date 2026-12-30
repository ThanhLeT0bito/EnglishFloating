using PteFloatingSentence.Core.Pte;

namespace PteFloatingSentence.Core.Tests;

[TestClass]
public class SwtFormTests
{
    [TestMethod]
    [DataRow(4, false)]
    [DataRow(5, true)]
    [DataRow(75, true)]
    [DataRow(76, false)]
    public void EnforcesInclusiveWordRange(int words, bool valid)
    {
        var result = SwtForm.Check(string.Join(" ", Enumerable.Repeat("word", words)) + ".");
        Assert.AreEqual(words, result.Words);
        Assert.AreEqual(valid, result.Valid);
    }

    [TestMethod]
    [DataRow("Young trees require regular watering.")]
    [DataRow("Dr. Lee measured 3.5 metres.")]
    [DataRow("Several trees, e.g., oaks, thrive.")]
    [DataRow("U.S. cities plant more trees.")]
    [DataRow("Trees don’t harm people's well-being.")]
    [DataRow("  “Young trees\r\nrequire   regular watering.”  ")]
    [DataRow("\"Do young trees need water?\"")]
    public void RecognisesOneSentence(string answer)
    {
        Assert.AreEqual(new FormResult(5, 1, true, false), SwtForm.Check(answer));
    }

    [TestMethod]
    [DataRow("", 0, false)]
    [DataRow(" \n ", 0, false)]
    [DataRow("Young trees require regular watering", 1, false)]
    [DataRow("Trees grow. They need water.", 2, true)]
    [DataRow("Trees grow. They need water", 2, false)]
    public void RequiresOneTerminatedSentence(string answer, int sentences, bool terminal)
    {
        var result = SwtForm.Check(answer);
        Assert.AreEqual(sentences, result.Sentences);
        Assert.AreEqual(terminal, result.HasTerminal);
        Assert.IsFalse(result.Valid);
    }

    [TestMethod]
    public void FlagsAmbiguousFinalAbbreviation()
    {
        Assert.AreEqual(new FormResult(5, 1, true, true), SwtForm.Check("Trees grow in the U.S."));
    }

    [TestMethod]
    public void FlagsPossibleSentenceBreakAfterInitialism()
    {
        Assert.IsTrue(SwtForm.Check("Trees grow in the U.S. They need water.").NeedsReview);
    }

    [TestMethod]
    public void SeedAnswersMeetFormRequirements()
    {
        foreach (var passage in Catalog.Seeds)
            Assert.IsTrue(SwtForm.Check(passage.ModelAnswer).Valid, passage.Title);
    }
}
