using System.Text.Json;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows.Tests;

[TestClass]
public sealed class CliIntegrationTests
{
    [TestMethod]
    public Task LiveClaudeCli() => VerifyAsync(AiProvider.ClaudeCli);

    [TestMethod]
    public Task LiveKiroCli() => VerifyAsync(AiProvider.KiroCli);

    [TestMethod]
    public async Task KiroBenchmark_ShortMixedSample()
    {
        if (Environment.GetEnvironmentVariable("PTE_BENCHMARK") != "1")
            Assert.Inconclusive("Opt in with PTE_BENCHMARK=1 to run one mixed sample.");
        using var client = new CliJsonClient(AiProvider.KiroCli);
        var schema = new
        {
            type = "OBJECT",
            properties = new
            {
                meaning = new { type = "STRING" }, split = new { type = "ARRAY", items = new { type = "STRING" } },
                writing = new { type = "STRING" }, grammar = new { type = "STRING" }, valid = new { type = "BOOLEAN" }
            }
        };
        var result = await client.GenerateAsync(
            "Answer five independent language questions. Return only JSON. Keep each answer under 15 words.",
            "meaning: What does bank mean in 'We sat on the river bank'? " +
            "split: Split 'It rained. We stayed home.' into sentences. " +
            "writing: Correct 'She go to school every day.' " +
            "grammar: Explain why 'I have lived here since 2020' uses present perfect. " +
            "valid: Is 'I purchased a bicycle' equivalent in meaning to 'I bought a bike'?",
            schema, AiRouting.KiroSonnet, default);
        Console.WriteLine($"{result.Info.Model} {result.Info.Elapsed.TotalSeconds:F2}s {result.Text}");
        using var doc = JsonDocument.Parse(result.Text);
        var root = doc.RootElement;
        Assert.AreEqual(AiRouting.KiroSonnet, result.Info.Model);
        Assert.AreEqual(2, root.GetProperty("split").GetArrayLength());
        Assert.IsTrue(root.GetProperty("valid").GetBoolean());
        StringAssert.Contains(root.GetProperty("writing").GetString()!, "goes");
        Assert.IsFalse(string.IsNullOrWhiteSpace(root.GetProperty("grammar").GetString()));
        Assert.IsFalse(string.IsNullOrWhiteSpace(root.GetProperty("meaning").GetString()));
    }

    [TestMethod]
    public async Task WritingGenerationTiming()
    {
        if (Environment.GetEnvironmentVariable("PTE_WRITING_TIMING") != "1")
            Assert.Inconclusive("Opt in with PTE_WRITING_TIMING=1 for two Kiro writing requests.");
        using var kiro = new CliJsonClient(AiProvider.KiroCli);
        using var gemini = new GeminiJsonClient(() => null);
        var settings = AppSettings.Default with { AiRouting = new AiRouting { Hybrid = true } };
        var router = new SwitchingJsonClient(() => AiProvider.Gemini, new Dictionary<AiProvider, IJsonLlmClient>
        {
            [AiProvider.Gemini] = gemini,
            [AiProvider.KiroCli] = kiro
        }, () => settings);
        var coach = new AiWritingCoach(router);
        var timer = System.Diagnostics.Stopwatch.StartNew();
        await coach.PrepareAsync();
        Console.WriteLine($"Preparation: {timer.Elapsed.TotalSeconds:F2}s");
        var recent = new List<string>();
        for (int i = 0; i < 2; i++)
        {
            timer.Restart();
            var prompt = await coach.GenerateAsync(new WritingRequest(["Weather"], WritingLevel.Medium,
                WritingExplanationLanguage.English, recent));
            Console.WriteLine($"Writing {i + 1}: {timer.Elapsed.TotalSeconds:F2}s {prompt.Call?.Model} {prompt.ReferenceEnglish}");
            Assert.AreEqual(AiRouting.KiroSonnet, prompt.Call?.Model);
            recent.Add(prompt.Vietnamese);
        }
    }

    private static async Task VerifyAsync(AiProvider provider)
    {
        if (Environment.GetEnvironmentVariable("PTE_LIVE_CLI") != "1")
            Assert.Inconclusive("Opt in with PTE_LIVE_CLI=1 to use CLI quota.");
        using var client = new CliJsonClient(provider);
        var schema = new
        {
            type = "OBJECT",
            properties = new { groups = new { type = "ARRAY", items = new { type = "STRING" } } }
        };
        foreach (var sample in new[] { "The sun is bright.", "We like green tea." })
        {
            var json = await client.GenerateJsonAsync("Put the exact input sentence in groups as its only element.", sample, schema);
            using var document = JsonDocument.Parse(json);
            Assert.AreEqual(sample, document.RootElement.GetProperty("groups")[0].GetString());
        }
    }
}
