using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows.Tests;

[TestClass]
public sealed class NativeLanguageAiTests
{
    private const WritingExplanationLanguage Native = WritingExplanationLanguage.Native;

    [DataTestMethod]
    [DataRow("ko", "Korean", "korean")]
    [DataRow("zh-Hans", "Simplified Chinese", "simplifiedChinese")]
    public async Task Writing_UsesTheNativeLanguageInEveryMode(string code, string name, string field)
    {
        foreach (var mode in WritingModes.All)
        foreach (var level in Enum.GetValues<WritingLevel>())
        {
            var made = await RecordingClient.Capture(c => new AiWritingCoach(c).GenerateAsync(
                new WritingRequest(["Travel"], level, Native, []) { Mode = mode, NativeLanguage = code }));
            AssertLanguage(made, name);
            StringAssert.Contains(made.Schema, $"\"{field}\"");

            var prompt = new WritingPrompt("原文", "I travel.", "Travel", level, WritingTips.Empty)
            { Mode = WritingModes.GenerationMode(mode), SourceEnglish = "I go.\nI rest.", NativeLanguage = code };
            AssertLanguage(await RecordingClient.Capture(c => new AiWritingCoach(c).CheckAsync(prompt, "I go.", Native)), name);
        }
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
    public void Prompt_WithoutSpacesIsLimitedByCharacters()
    {
        var chinese = MeaningLanguages.FindNative("zh-Hans");
        static string Json(int length) =>
            $$"""{"simplifiedChinese":"{{new string('我', length)}}","english":"I travel.","topic":"Travel"}""";

        AiWritingCoach.ParsePrompt(Json(120), WritingPracticeMode.Translate, WritingLevel.Easy, ["Travel"], 1, chinese);
        Assert.ThrowsException<InvalidOperationException>(() =>
            AiWritingCoach.ParsePrompt(Json(121), WritingPracticeMode.Translate, WritingLevel.Easy, ["Travel"], 1, chinese));
    }

    private static void AssertLanguage((string System, string Data, string Schema) call, string name)
    {
        StringAssert.Contains(call.System, name);
        Assert.IsFalse((call.System + call.Data + call.Schema).Contains("vietnamese", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(call.System.Contains("in Native", StringComparison.Ordinal));
    }
}
