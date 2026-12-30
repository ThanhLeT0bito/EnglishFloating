using System.Text.Json;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows.Tests;

[TestClass]
public sealed class NativeLanguageAiTests
{
    private const WritingExplanationLanguage Native = WritingExplanationLanguage.Native;

    [TestMethod]
    public async Task Writing_UsesTheNativeLanguageInEveryMode()
    {
        foreach (var native in MeaningLanguages.Native.Where(language => language.Code != MeaningLanguages.Vietnamese))
        foreach (var mode in WritingModes.All)
        foreach (var level in Enum.GetValues<WritingLevel>())
        {
            var made = await RecordingClient.Capture(c => new AiWritingCoach(c).GenerateAsync(
                new WritingRequest(["Travel"], level, Native, []) { Mode = mode, NativeLanguage = native.Code }));
            AssertLanguage(made, native.Name);
            StringAssert.Contains(made.Schema, $"\"{native.JsonField}\"");

            var prompt = new WritingPrompt("原文", "I travel.", "Travel", level, WritingTips.Empty)
            { Mode = WritingModes.GenerationMode(mode), SourceEnglish = "I go.\nI rest.", NativeLanguage = native.Code };
            AssertLanguage(await RecordingClient.Capture(c => new AiWritingCoach(c).CheckAsync(prompt, "I go.", Native)), native.Name);
        }
    }

    [TestMethod]
    public void LevelRules_ForOtherLanguagesSetTheLengthInEnglishWords()
    {
        foreach (var native in MeaningLanguages.Native.Where(language => language.Code != MeaningLanguages.Vietnamese))
        foreach (var (level, words) in new[] { (WritingLevel.Easy, "5-10"), (WritingLevel.Medium, "10-16"), (WritingLevel.Hard, "14-20") })
        {
            StringAssert.Contains(AiWritingCoach.LevelRules(level, native),
                $"{native.NameWithArticle} sentence whose natural English translation has {words} words", native.Code);
        }
    }

    [DataTestMethod]
    [DataRow(WritingLevel.Easy, "Easy: a Vietnamese sentence of 5-10 words ")]
    [DataRow(WritingLevel.Medium, "Medium: a Vietnamese sentence of 10-16 words ")]
    [DataRow(WritingLevel.Hard, "Hard: a Vietnamese sentence of 14-24 words ")]
    public void LevelRules_ForVietnameseCountVietnameseWords(WritingLevel level, string start) =>
        StringAssert.StartsWith(AiWritingCoach.LevelRules(level), start);

    [DataTestMethod]
    [DataRow("ko", "Korean")]
    [DataRow("vi", "Vietnamese")]
    public async Task CollocationsDrill_NamesTheLearnersLanguage(string code, string name)
    {
        var topic = GrammarTopics.Find("collocations")!;

        var made = await Generate(code, topic);
        var checkedCall = await Check(code, topic);

        StringAssert.Contains(made.System, $"a word-for-word translation from {name} is wrong");
        if (code != MeaningLanguages.Vietnamese)
        {
            AssertLanguage(made, name);
            AssertLanguage(checkedCall, name);
        }
    }

    [TestMethod]
    public async Task EveryGrammarDrill_IsFreeOfVietnameseForOtherLearners()
    {
        foreach (var topic in GrammarTopics.All)
        {
            AssertLanguage(await Generate("ko", topic), "Korean");
            AssertLanguage(await Check("ko", topic), "Korean");
        }
    }

    private static Task<(string System, string Data, string Schema)> Generate(string code, GrammarTopic topic) =>
        RecordingClient.Capture(c => new AiWritingCoach(c).GenerateAsync(
            new WritingRequest(["Travel"], WritingLevel.Medium, Native, []) { NativeLanguage = code, FocusTopic = topic }));

    private static Task<(string System, string Data, string Schema)> Check(string code, GrammarTopic topic)
    {
        var prompt = new WritingPrompt("원문", "I travel.", "Travel", WritingLevel.Medium, WritingTips.Empty)
        { NativeLanguage = code, FocusTopicKey = topic.Key };
        return RecordingClient.Capture(c => new AiWritingCoach(c).CheckAsync(prompt, "I go.", Native));
    }

    [TestMethod]
    public async Task Analysis_UsesTheNativeLanguageOfThePrompt()
    {
        var prompt = new WritingPrompt("원문", "I travel.", "Travel", WritingLevel.Easy, WritingTips.Empty) { NativeLanguage = "ko" };
        var feedback = new WritingFeedback(80, WritingVerdict.Almost, "I travel.", null, "Ok.", []);

        var call = await RecordingClient.Capture(c => new AiWritingCoach(c).AnalyzeAsync(prompt, "I go.", feedback, Native, default));

        AssertLanguage(call, "Korean");
        StringAssert.StartsWith(call.Data, "{\"Korean\":");
    }

    [TestMethod]
    public void Prompt_IsReadFromTheNativeFields()
    {
        var korean = MeaningLanguages.FindNative("ko");
        const string json = """
            {"korean":"나는 여행한다.","english":"I travel a lot.","topic":"Travel",
             "tips":{"vocabulary":[{"korean":"여행","english":"travel"}],"grammar":"g","starter":"I"}}
            """;

        var prompt = AiWritingCoach.ParsePrompt(json, WritingPracticeMode.Translate, WritingLevel.Easy, ["Travel"], 1, korean);

        Assert.AreEqual("나는 여행한다.", prompt.Vietnamese);
        Assert.AreEqual("여행", prompt.Tips.Vocabulary.Single().Vietnamese);
        Assert.AreEqual("ko", prompt.NativeLanguage);
        Assert.ThrowsException<InvalidOperationException>(() =>
            AiWritingCoach.ParsePrompt(json, WritingPracticeMode.Translate, WritingLevel.Easy, ["Travel"], 1));
    }

    [TestMethod]
    public void Prompt_WithoutSpacesIsLimitedByTextElements()
    {
        // Thai vowel and tone marks join their consonant: two UTF-16 units, one text element.
        ParseThai(string.Concat(Enumerable.Repeat("กิ", 200)));
        Assert.ThrowsException<InvalidOperationException>(() => ParseThai(new string('ก', 201)));
    }

    [TestMethod]
    public void Prompt_AcceptsTheThaiMeaningOfALongSentence()
    {
        const string english = "Although the government has invested heavily in public transport over the past decade, " +
            "many residents still prefer to drive their own cars because buses are often crowded, slow and unreliable.";
        const string thai = "แม้ว่ารัฐบาลจะลงทุนอย่างมหาศาลในระบบขนส่งสาธารณะตลอดช่วงสิบปีที่ผ่านมา " +
            "แต่ประชาชนจำนวนมากยังคงชอบขับรถยนต์ส่วนตัวของตนเอง เพราะรถโดยสารประจำทางมักจะแน่นขนัด แล่นช้า และเชื่อถือไม่ได้";
        Assert.AreEqual(30, WritingTipRules.WordCount(english));

        Assert.AreEqual(thai, ParseThai(thai, english).Vietnamese);
    }

    // A paraphrase may have a model answer of up to 30 English words.
    private static WritingPrompt ParseThai(string thai, string english = "I travel.")
    {
        var json = JsonSerializer.Serialize(new { source = "I go on trips.", english, thai, topic = "Travel" });
        return AiWritingCoach.ParsePrompt(json, WritingPracticeMode.Paraphrase, WritingLevel.Hard, ["Travel"], 1,
            MeaningLanguages.FindNative("th"));
    }

    private static void AssertLanguage((string System, string Data, string Schema) call, string name)
    {
        StringAssert.Contains(call.System, name);
        Assert.IsFalse((call.System + call.Data + call.Schema).Contains("vietnamese", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(call.System.Contains("in Native", StringComparison.Ordinal));
    }
}
