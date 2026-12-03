using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows.Tests;

[TestClass]
public sealed class AiTranscriptAssistantTests
{
    [TestMethod]
    public void ParseExplanation_ReadsAllFields()
    {
        var e = AiTranscriptAssistant.ParseExplanation("""
            {"phrase":"circle back","ipa":"/ˈsɜːkəl bæk/","meaningEnglish":"return to a topic later",
             "meaningVietnamese":"quay lại chủ đề sau","example":"Let's circle back tomorrow.","note":"business idiom"}
            """);
        Assert.AreEqual("circle back", e.Phrase);
        Assert.AreEqual("quay lại chủ đề sau", e.MeaningVietnamese);
        Assert.AreEqual("business idiom", e.Note);
    }

    [TestMethod]
    public void ParseExplanation_EmptyMeanings_Throws() =>
        Assert.ThrowsException<InvalidOperationException>(() => AiTranscriptAssistant.ParseExplanation("""{"phrase":"x"}"""));

    [TestMethod]
    public void ParseTranslations_PadsAndTruncatesToExpectedCount()
    {
        CollectionAssert.AreEqual(new[] { "a", "" }, AiTranscriptAssistant.ParseTranslations("""{"translations":["a"]}""", 2).ToArray());
        CollectionAssert.AreEqual(new[] { "a" }, AiTranscriptAssistant.ParseTranslations("""{"translations":["a","b"]}""", 1).ToArray());
    }

    [TestMethod]
    public void ParseSummary_SkipsEmptyItems()
    {
        var s = AiTranscriptAssistant.ParseSummary("""
            {"summaryEnglish":"We agreed.","summaryVietnamese":"Đã thống nhất.","actionItems":["Tom: fix bug",""],"decisions":[]}
            """);
        CollectionAssert.AreEqual(new[] { "Tom: fix bug" }, s.ActionItems.ToArray());
        StringAssert.Contains(s.ToPlainText(), "- Tom: fix bug");
    }

    [TestMethod]
    public void ParseReply_RequiresReply()
    {
        Assert.AreEqual("Hi!", AiTranscriptAssistant.ParseReply("""{"reply":"Hi!","betterWay":"","note":""}""").Reply);
        Assert.ThrowsException<InvalidOperationException>(() => AiTranscriptAssistant.ParseReply("not json"));
    }
}
