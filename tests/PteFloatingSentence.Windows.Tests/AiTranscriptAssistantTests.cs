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

    private sealed class PartnerClient : IJsonLlmClient
    {
        public string ProviderName => "Test";
        public bool HasKey => true;
        public string Input = "";
        public string Instruction = "";

        public Task<string> GenerateJsonAsync(string systemInstruction, string userText, object responseSchema,
            double? temperature = null, CancellationToken cancellationToken = default)
        {
            Instruction = systemInstruction;
            Input = userText;
            return Task.FromResult("""{"reply":"Once upon a time...","betterWay":"Yes, please","note":"redundant"}""");
        }
    }

    [DataTestMethod]
    [DataRow("A1", "one-word answers")]
    [DataRow("A2", "one concrete question")]
    public async Task BeginnerTopic_KeepsRoleAndLevelAcrossTurns(string level, string guidance)
    {
        var client = new PartnerClient();
        var partner = new AiTranscriptAssistant(client);
        var scenario = ConversationTopic.All.Single(t => t.Title == "At a café").Resolve("");
        await partner.OpenConversationAsync(scenario, level, default);
        StringAssert.Contains(client.Input, "barista");
        StringAssert.Contains(client.Instruction, guidance);
        await partner.ReplyAsync(scenario, level, [], "Coffee", default);
        StringAssert.Contains(client.Input, "barista");
        StringAssert.Contains(client.Instruction, guidance);
    }

    [TestMethod]
    public async Task Reply_KeepsRolesAndLatestMessageSeparateAndDropsIdenticalFeedback()
    {
        var client = new PartnerClient();
        var partner = new AiTranscriptAssistant(client);
        var reply = await partner.ReplyAsync("Story time", "B1",
            [new(ConversationRole.User, "Tell me a story.", "private hint"), new(ConversationRole.Assistant, "Would you like a short one?")],
            "Yes, please", default);
        using var doc = System.Text.Json.JsonDocument.Parse(client.Input);
        var input = doc.RootElement;
        Assert.AreEqual("Story time", input.GetProperty("scenario").GetString());
        Assert.AreEqual("partner", input.GetProperty("dialogue")[1].GetProperty("speaker").GetString());
        Assert.AreEqual("Yes, please", input.GetProperty("latestLearnerMessage").GetString());
        StringAssert.Contains(client.Instruction, "B1");
        Assert.IsFalse(client.Input.Contains("private hint"));
        Assert.AreEqual("", reply.BetterWay);
        Assert.AreEqual("", reply.Note);
    }
}
