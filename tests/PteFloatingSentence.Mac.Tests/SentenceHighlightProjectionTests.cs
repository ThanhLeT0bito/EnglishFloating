using PteFloatingSentence.Core;

namespace PteFloatingSentence.Mac.Tests;

[TestClass]
public sealed class SentenceHighlightProjectionTests
{
    [TestMethod]
    public void Project_HighlightsMultiwordVocabularyWithoutLosingBreaks()
    {
        var vocabulary = new VocabularyItem(Guid.NewGuid(), "small toys", "small toys");
        var sentence = new StudySentence(Guid.NewGuid(), "I like small toys after school.",
            Vocabulary: [vocabulary], PhraseBreakAfterWordIndices: [4]);

        var result = SentenceHighlightProjection.Project(sentence, true);

        Assert.AreEqual(vocabulary.Id, result.Single(part => part.VocabularyId is not null).VocabularyId);
        Assert.AreEqual("small toys", result.Single(part => part.VocabularyId is not null).Text);
        Assert.AreEqual(SentencePhrasing.GetDisplayText(sentence.Text, sentence.PhraseBreakAfterWordIndices),
            string.Concat(result.Select(part => part.Text)));
    }

    [TestMethod]
    public void Project_DisabledVocabularyHasNoHighlights()
    {
        var sentence = new StudySentence(Guid.NewGuid(), "I like small toys.", Vocabulary:
            [new VocabularyItem(Guid.NewGuid(), "small toys", "small toys")]);

        var result = SentenceHighlightProjection.Project(sentence, false);

        Assert.IsTrue(result.All(part => part.VocabularyId is null));
    }

    [TestMethod]
    public void Project_RejectedSubstringMatchDoesNotSkipValidWholePhraseMatch()
    {
        var vocabulary = new VocabularyItem(Guid.NewGuid(), "a a", "a a");
        var sentence = new StudySentence(Guid.NewGuid(), "xa a a", Vocabulary: [vocabulary]);

        var result = SentenceHighlightProjection.Project(sentence, true);

        var highlighted = result.Single(part => part.VocabularyId is not null);
        Assert.AreEqual(vocabulary.Id, highlighted.VocabularyId);
        Assert.AreEqual("a a", highlighted.Text);
        Assert.AreEqual("xa a a", string.Concat(result.Select(part => part.Text)));
    }
}
