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

    [DataTestMethod]
    [DataRow("vi", "a Vietnamese", "words", "5-10", "10-16", "14-24")]
    [DataRow("zh-Hans", "a Simplified Chinese", "characters", "8-14", "14-24", "24-38")]
    [DataRow("zh-Hant", "a Traditional Chinese", "characters", "8-14", "14-24", "24-38")]
    [DataRow("ja", "a Japanese", "characters", "12-22", "22-36", "36-55")]
    [DataRow("th", "a Thai", "characters", "20-38", "38-65", "65-100")]
    [DataRow("ko", "a Korean", "words", "3-6", "6-10", "10-15")]
    [DataRow("ru", "a Russian", "words", "4-7", "7-12", "12-18")]
    [DataRow("ne", "a Nepali", "words", "4-7", "7-12", "12-18")]
    [DataRow("id", "an Indonesian", "words", "4-8", "8-13", "13-20")]
    [DataRow("hi", "a Hindi", "words", "5-9", "9-16", "16-24")]
    [DataRow("es", "a Spanish", "words", "5-9", "9-15", "15-23")]
    [DataRow("pt", "a Portuguese", "words", "5-9", "9-15", "15-23")]
    [DataRow("fr", "a French", "words", "5-9", "9-15", "15-23")]
    public async Task SentenceLengths_ArePromptedPerLanguage(string code, string language, string unit,
        string easy, string medium, string hard)
    {
        foreach (var (level, range) in new[] { (WritingLevel.Easy, easy), (WritingLevel.Medium, medium), (WritingLevel.Hard, hard) })
        {
            var call = await RecordingClient.Capture(c => new AiWritingCoach(c).GenerateAsync(
                new WritingRequest(["Travel"], level, Native, []) { NativeLanguage = code }));

            StringAssert.Contains(call.Data, $"{level}: {language} sentence of {range} {unit} ");
        }
    }

    [TestMethod]
    public void SentenceLengths_AreOrderedAndFitTheSafetyLimits()
    {
        foreach (var native in MeaningLanguages.Native)
        {
            var (easy, medium, hard) = native.Sentences;
            foreach (var (min, max) in new[] { easy, medium, hard })
                Assert.IsTrue(min > 0 && min < max, native.Code);
            Assert.IsTrue(easy.Min < medium.Min && medium.Min < hard.Min, native.Code);
            Assert.IsTrue(easy.Max < medium.Max && medium.Max < hard.Max, native.Code);
            Assert.IsTrue(hard.Max <= (native.UsesSpaces ? AiWritingCoach.MaxVietnameseWords : AiWritingCoach.MaxNativeCharacters), native.Code);
        }
    }

    [TestMethod]
    public void EnglishReferenceCap_IsLongerOutsideVietnamese()
    {
        Assert.AreEqual(25, WordCount(Parse("ko", 25).ReferenceEnglish));
        Assert.ThrowsException<InvalidOperationException>(() => Parse("vi", 25));
    }

    [TestMethod]
    public async Task EnglishReferenceCap_IsTheSameInThePromptAndTheParser()
    {
        foreach (var native in MeaningLanguages.Native)
        foreach (var mode in new[] { WritingPracticeMode.Translate, WritingPracticeMode.Reverse })
        {
            var call = await RecordingClient.Capture(c => new AiWritingCoach(c).GenerateAsync(
                new WritingRequest(["Travel"], WritingLevel.Hard, Native, []) { Mode = mode, NativeLanguage = native.Code }));
            var cap = native.Code == MeaningLanguages.Vietnamese ? 20 : 30;

            StringAssert.Contains(call.System, $"of at most {cap} words", native.Code);
            Parse(native.Code, cap, mode);
            Assert.ThrowsException<InvalidOperationException>(() => Parse(native.Code, cap + 1, mode), native.Code);
        }
    }

    private static int WordCount(string text) => WritingTipRules.WordCount(text);

    private static WritingPrompt Parse(string code, int englishWords, WritingPracticeMode mode = WritingPracticeMode.Translate)
    {
        var native = MeaningLanguages.FindNative(code);
        var json = JsonSerializer.Serialize(new Dictionary<string, string>
        {
            [native.JsonField] = "原文",
            ["english"] = string.Join(' ', Enumerable.Repeat("go", englishWords)),
            ["topic"] = "Travel"
        });
        return AiWritingCoach.ParsePrompt(json, mode, WritingLevel.Hard, ["Travel"], 1, native);
    }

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

    [TestMethod]
    public async Task PteWriting_UsesTheNativeLanguage()
    {
        foreach (var native in MeaningLanguages.Native.Where(language => language.Code != MeaningLanguages.Vietnamese))
        foreach (var level in Enum.GetValues<WritingLevel>())
        {
            var made = await RecordingClient.Capture(c => new AiPteWritingCoach(c).GenerateAsync(
                new PteGenerateRequest(new WritingTopic("t", "Travel"), level, Native, []) { NativeLanguage = native.Code }));
            AssertLanguage(made, native.Name);
            StringAssert.Contains(made.Schema, $"\"{native.JsonField}\"");

            // An old situation translated into Vietnamese is still reviewed in the learner's current language.
            var task = new PteTask { Level = level, Title = "T", Situation = "S", Points = ["P"], VietnameseTranslation = "Cũ" };
            AssertLanguage(await RecordingClient.Capture(c => new AiPteWritingCoach(c)
                .ReviewAsync(task, "I go.", Native, default, native.Code)), native.Name);
        }
    }

    [TestMethod]
    public void PteSituation_IsReadFromTheNativeFields()
    {
        const string json = """
            {"title":"T","situation":"S","korean":"주말 이야기","points":["a","b"],
             "tips":{"vocabulary":[{"korean":"여행","english":"travel"}],"guide":"g","opening":"I"}}
            """;
        var request = new PteGenerateRequest(new WritingTopic("t", "Travel"), WritingLevel.Easy, Native, []) { NativeLanguage = "ko" };

        var task = AiPteWritingCoach.ParseSituation(json, request, default);

        Assert.AreEqual("주말 이야기", task.VietnameseTranslation);
        Assert.AreEqual("ko", task.TranslationLanguage);
        Assert.AreEqual("여행", task.Tips.Vocabulary.Single().Vietnamese);
    }

    [TestMethod]
    public async Task GrammarLesson_UsesTheNativeLanguage()
    {
        var topic = GrammarTopics.Find("present-simple")!;
        foreach (var native in MeaningLanguages.Native.Where(language => language.Code != MeaningLanguages.Vietnamese))
        foreach (var language in Enum.GetValues<WritingExplanationLanguage>())
        {
            var call = await Lesson(topic, language, native.Code);
            AssertLanguage(call, native.Name);
            StringAssert.Contains(call.Schema, $"\"{native.JsonField}\"");
            StringAssert.Contains(call.System, $"for {native.SpeakerWithArticle} learner");
            StringAssert.Contains(call.System, $"say how {native.Name} expresses");
            StringAssert.Contains(call.System, $"mistakes that {native.Speaker} learners typically make");
            StringAssert.Contains(call.System, $"a natural {native.Name} translation");
        }

        StringAssert.Contains((await Lesson(topic, Native, "ko")).Schema, "\"korean\"");
    }

    [DataTestMethod]
    [DataRow("ko", "Korean")]
    [DataRow("vi", "Vietnamese")]
    public async Task CollocationsLesson_NamesTheLearnersLanguage(string code, string name)
    {
        var call = await Lesson(GrammarTopics.Find("collocations")!, Native, code);

        StringAssert.Contains(call.Data, $"a word-for-word translation from {name} is wrong");
        if (code != MeaningLanguages.Vietnamese)
            AssertLanguage(call, name);
    }

    [TestMethod]
    public void GrammarLesson_IsReadFromTheNativeFields()
    {
        const string json = """
            {"essence":"E","examples":[{"english":"I travel.","korean":"나는 여행한다."}]}
            """;

        var lesson = AiGrammarTutor.ParseLesson(json, GrammarTopics.Find("present-simple")!, Native, default, MeaningLanguages.FindNative("ko"));

        Assert.AreEqual("나는 여행한다.", lesson.Examples.Single().Vietnamese);
        Assert.AreEqual("ko", lesson.NativeLanguage);
    }

    private static Task<(string System, string Data, string Schema)> Lesson(GrammarTopic topic, WritingExplanationLanguage language, string code) =>
        RecordingClient.Capture(c => new AiGrammarTutor(c).CreateLessonAsync(topic, language, default, code));

    [TestMethod]
    public void PteEmailRules_NameVietnameseRecipientsOnlyForVietnameseLearners()
    {
        StringAssert.Contains(AiPteWritingCoach.LevelRules(WritingLevel.Medium),
            "(for example Ms Lan, the building manager; Mr Minh, your landlord; or a named teacher,");
        Assert.AreEqual(AiPteWritingCoach.LevelRules(WritingLevel.Medium),
            AiPteWritingCoach.LevelRules(WritingLevel.Medium, MeaningLanguages.FindNative("vi")));

        foreach (var native in MeaningLanguages.Native.Where(language => language.Code != MeaningLanguages.Vietnamese))
        {
            var rules = AiPteWritingCoach.LevelRules(WritingLevel.Medium, native);

            StringAssert.Contains(rules, "(for example Ms Taylor, the building manager; Mr Evans, your landlord; or a named teacher,", native.Code);
            Assert.IsFalse(rules.Contains("Ms Lan", StringComparison.Ordinal) || rules.Contains("Mr Minh", StringComparison.Ordinal), native.Code);
        }
    }

    [TestMethod]
    public async Task SwtAndMeetingPrompts_UseTheNativeLanguage()
    {
        var passage = Core.Pte.Catalog.Seeds[0];
        var attempt = new Core.Pte.Attempt(Guid.Empty, passage.Id, passage.Revision, "swt", default, null, "An answer.", [], "", null, false);
        var meeting = new TranscriptRecording(Guid.Empty, "Standup", default, 5,
            [new TranscriptLine(TranscriptSource.Microphone, 0, "We ship on Friday.", 0, 2, true)]);
        var talk = new ConversationRecord(Guid.Empty, "n", "Cafe", "A2", default,
            [new ConversationTurn(ConversationRole.Assistant, "Tea or coffee?")]);

        foreach (var native in MeaningLanguages.Native.Where(language => language.Code != MeaningLanguages.Vietnamese))
        {
            var code = native.Code;
            // hintVi is a saved field name, so only the SWT instructions are checked.
            var review = await RecordingClient.Capture(c => new AiSwtReviewer(c).ReviewAsync(passage, attempt, default, code));
            StringAssert.Contains(review.System, $"explanation in {native.Name} in each hintVi");
            StringAssert.Contains(review.System, $"feedback in {native.Name} as arrays");
            Assert.IsFalse(review.System.Contains("Vietnamese", StringComparison.OrdinalIgnoreCase));

            var calls = new Func<RecordingClient, Task>[]
            {
                c => new AiTranscriptAssistant(c).ExplainAsync("touch base", "Let's touch base.", default, code),
                c => new AiTranscriptAssistant(c).TranslateAsync(["Hello."], default, code),
                c => new AiTranscriptAssistant(c).SummarizeAsync(meeting, default, code),
                c => new AiTranscriptAssistant(c).SuggestReplyAsync(talk, default, code),
                c => new AiTranscriptAssistant(c).ReplyAsync("Cafe", "A2", talk.Turns, "Tea please", default, code),
                c => new AiTranscriptAssistant(c).OpenConversationAsync("Cafe", "A2", default, code)
            };
            foreach (var call in calls)
            {
                var sent = await RecordingClient.Capture(call);
                var all = sent.System + sent.Data + sent.Schema;
                // The language is named in the text, or only in a field name such as summaryKorean.
                Assert.IsTrue(all.Contains(native.Name, StringComparison.Ordinal)
                    || all.Contains(native.JsonSuffix, StringComparison.Ordinal), all);
                Assert.IsFalse(all.Contains("vietnamese", StringComparison.OrdinalIgnoreCase), all);
                Assert.IsFalse(all.Contains("tiếng Việt", StringComparison.OrdinalIgnoreCase), all);
            }
        }
    }

    [TestMethod]
    public void MeetingAnswers_AreReadFromTheNativeFields()
    {
        var explanation = AiTranscriptAssistant.ParseExplanation(
            """{"phrase":"apply","meaningEnglish":"ask","meaningSimplifiedChinese":"申请"}""", "zh-Hans");
        Assert.AreEqual("申请", explanation.MeaningVietnamese);

        var summary = AiTranscriptAssistant.ParseSummary(
            """{"summaryEnglish":"Done.","summaryKorean":"완료.","actionItems":[],"decisions":[]}""", "ko");
        Assert.AreEqual("완료.", summary.SummaryVietnamese);
        Assert.AreEqual("ko", summary.NativeLanguage);
    }

    [TestMethod]
    public async Task Hint_IsReadFromTheNativeField()
    {
        var talk = new ConversationRecord(Guid.Empty, "n", "Cafe", "A2", default,
            [new ConversationTurn(ConversationRole.Assistant, "Tea or coffee?")]);
        var client = new AnswerClient("""{"english":"Tea, please.","korean":"차 주세요."}""");

        var hint = await new AiTranscriptAssistant(client).SuggestReplyAsync(talk, default, "ko");

        Assert.AreEqual("차 주세요.", hint.Vietnamese);
    }

    [TestMethod]
    public void Summary_NamesTheLanguage()
    {
        var summary = new MeetingSummary("Done.", "완료.", [], []) { NativeLanguage = "ko" };
        StringAssert.Contains(summary.ToPlainText(), "Summary (Korean)");
        StringAssert.Contains((summary with { NativeLanguage = "vi" }).ToPlainText(), "Tóm tắt");
    }

    private sealed class AnswerClient(string answer) : IJsonLlmClient
    {
        public bool HasKey => true;
        public string ProviderName => "Test";
        public Task<string> GenerateJsonAsync(string systemInstruction, string userText, object responseSchema,
            double? temperature = null, CancellationToken cancellationToken = default) => Task.FromResult(answer);
    }

    private static void AssertLanguage((string System, string Data, string Schema) call, string name)
    {
        StringAssert.Contains(call.System, name);
        Assert.IsFalse((call.System + call.Data + call.Schema).Contains("vietnamese", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(call.System.Contains("in Native", StringComparison.Ordinal));
    }
}
