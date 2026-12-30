using System.IO;
using System.Text.Json;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows.Tests;

[TestClass]
public sealed class HybridAiTests
{
    private static AiRoute Gemini(int index) => new(AiProvider.Gemini, AiRouting.Models(AiProvider.Gemini)[index]);

    [TestMethod]
    public async Task LegacyAndCustomSettings_RoundTrip()
    {
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            var store = new JsonSettingsStore(Path.Combine(dir.FullName, "settings.json"));
            await File.WriteAllTextAsync(store.FilePath, """{"Version":2,"AiProvider":2,"ClaudeApiKeyConfigured":true}""");
            var old = await store.LoadAsync();
            Assert.IsFalse(old.AiRouting.Hybrid);
            Assert.AreEqual(AiPreset.Balanced, old.AiRouting.Preset);
            Assert.AreEqual(AiProvider.Claude, old.AiProvider);
            Assert.IsTrue(old.ClaudeApiKeyConfigured);
            var routes = new AiRouting { Hybrid = true, Preset = AiPreset.Custom,
                Custom = new() { [AiFeature.WritingCheck] = Gemini(1) } };
            await store.SaveAsync(SettingsUpdateMerger.MergeEditableFields(old, old with { AiRouting = routes }));
            var loaded = await store.LoadAsync();
            Assert.IsTrue(loaded.AiRouting.Hybrid);
            Assert.AreEqual(Gemini(1), loaded.AiRouting.Route(AiFeature.WritingCheck));
            Assert.AreEqual(AiProvider.Claude, loaded.AiProvider);
        }
        finally { dir.Delete(true); }
    }

    [TestMethod]
    public void Presets_UseKnownModelsAndNoImplicitFallback()
    {
        foreach (var preset in Enum.GetValues<AiPreset>())
        foreach (var feature in Enum.GetValues<AiFeature>())
        {
            var settings = new AiRouting { Hybrid = true, Preset = preset };
            var route = settings.Route(feature);
            Assert.IsTrue(AiRouting.Models(route.Provider).Contains(route.Model));
            Assert.IsNull(settings.Fallback(route.Provider));
            if (feature != AiFeature.DeepAnalysis)
                Assert.IsFalse(route.Model.Contains("opus"));
        }
        var balanced = new AiRouting();
        Assert.AreEqual(AiRouting.Groq, balanced.Route(AiFeature.VocabularyGrading).Model);
        Assert.AreEqual(AiRouting.Haiku, balanced.Route(AiFeature.SentencePhrasing).Model);
        Assert.AreEqual("sonnet", balanced.Route(AiFeature.WritingCheck).Model);
        Assert.AreEqual(AiRouting.KiroSonnet, balanced.Route(AiFeature.WritingGenerate).Model);
        Assert.AreEqual("opus", balanced.Route(AiFeature.DeepAnalysis).Model);
    }

    [TestMethod]
    public async Task RealServiceCalls_SelectExactModelsAndCacheOnlyLookups()
    {
        var handler = GeminiTestHandler.Returning(
            """{"meanings":["bank"]}""",
            """{"correct":true,"feedback":"OK"}""",
            """{"correct":false,"feedback":"No"}""",
            """{"vietnamese":"Tôi thích trà.","english":"I like tea.","topic":"Food","tips":{"grammar":"Simple present","starter":"I","vocabulary":[]}}""",
            """{"score":100,"correctedSentence":"I like tea.","summary":"Good.","issues":[]}""",
            """{"analysis":"Practice."}""",
            """{"essence":"A habit","examples":[{"english":"She works."}]}""");
        using var api = new GeminiJsonClient(() => "test", new HttpClient(handler));
        var routes = new AiRouting { Hybrid = true, Preset = AiPreset.Custom, Custom = new()
        {
            [AiFeature.VocabularyTranslation] = Gemini(1), [AiFeature.VocabularyGrading] = Gemini(2),
            [AiFeature.WritingGenerate] = Gemini(0), [AiFeature.WritingCheck] = Gemini(1),
            [AiFeature.DeepAnalysis] = Gemini(2), [AiFeature.GrammarLesson] = Gemini(1)
        }};
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            var router = new SwitchingJsonClient(() => AiProvider.Groq,
                new Dictionary<AiProvider, IJsonLlmClient> { [AiProvider.Gemini] = api },
                () => AppSettings.Default with { AiRouting = routes }) { Cache = new(dir.FullName) };
            var vocabulary = new AiVocabularyChecker(router);
            var language = MeaningLanguages.Find("vi");
            for (int i = 0; i < 2; i++)
                await vocabulary.TranslateMeaningsAsync([new("bank", "financial institution")], language);
            for (int i = 0; i < 2; i++)
                await vocabulary.GradeMeaningAsync("bank", "financial institution", "bank", language);
            var writing = new AiWritingCoach(router);
            var prompt = await writing.GenerateAsync(new WritingRequest(["Food"], WritingLevel.Medium, WritingExplanationLanguage.English, []));
            var feedback = await writing.CheckAsync(prompt, "I like tea.", WritingExplanationLanguage.English);
            Assert.AreEqual(5, handler.RequestUris.Count);
            await writing.AnalyzeAsync(prompt, "I like tea.", feedback, WritingExplanationLanguage.English, default);
            var library = GrammarLessonLibrary.InMemory(new AiGrammarTutor(router));
            var topic = GrammarTopics.Find("present-simple")!;
            await library.GetAsync(topic, WritingExplanationLanguage.English);
            await library.GetAsync(topic, WritingExplanationLanguage.English);
            await library.GetAsync(topic, WritingExplanationLanguage.English, refresh: true);
            int[] expected = [1, 2, 2, 0, 1, 2, 1, 1];
            Assert.AreEqual(expected.Length, handler.RequestUris.Count);
            for (int i = 0; i < expected.Length; i++)
                StringAssert.Contains(handler.RequestUris[i], Gemini(expected[i]).Model);
        }
        finally { dir.Delete(true); }
    }

    [TestMethod]
    public async Task Fallback_RequiresOptInAndNeverRunsOnCancellation()
    {
        var handler = GeminiTestHandler.Returning("{}");
        using var api = new GeminiJsonClient(() => null);
        using var backup = new GeminiJsonClient(() => "key", new HttpClient(handler));
        var settings = new AiRouting { Hybrid = true, Preset = AiPreset.Custom,
            Custom = new() { [AiFeature.WritingCheck] = Gemini(0) }, AllowFallback = true };
        Assert.AreEqual(AiProvider.KiroCli, settings.Fallback(AiProvider.Gemini)!.Provider);
        settings = settings with { AllowApiFallback = true };
        var router = new SwitchingJsonClient(() => AiProvider.Gemini, new Dictionary<AiProvider, IJsonLlmClient>
            { [AiProvider.Gemini] = api, [AiProvider.Groq] = backup }, () => AppSettings.Default with { AiRouting = settings });
        Task<string> Request(CancellationToken token) => router.RequestAsync(AiFeature.WritingCheck, "a", "b",
            new { type = "OBJECT" }, 0, r => r.Text, token);
        await Assert.ThrowsExceptionAsync<OperationCanceledException>(() => Request(new CancellationToken(true)));
        Assert.AreEqual(0, handler.RequestUris.Count);
        Assert.AreEqual("{}", await Request(default));
        Assert.AreEqual(1, handler.RequestUris.Count);
        StringAssert.Contains(handler.RequestUris[0], "gpt-oss-120b");
    }

    [TestMethod]
    public void Usage_OnlyPricesReportedTokensForKnownModels()
    {
        using var doc = JsonDocument.Parse("""{"usage":{"prompt_tokens":100,"completion_tokens":50}}""");
        var usage = TokenUsage.Read(doc.RootElement)!;
        Assert.AreEqual(0.0000685m, usage.Estimate(AiRouting.Groq));
        Assert.IsNull(usage.Estimate("unknown"));
    }
}
