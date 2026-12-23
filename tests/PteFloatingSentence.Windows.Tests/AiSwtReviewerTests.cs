using System.IO;
using System.Text.Json;
using PteFloatingSentence.Core.Pte;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows.Tests;

[TestClass]
public class AiSwtReviewerTests
{
    private static readonly Passage Trees = new("trees", 1, "Environment", "B1", "Trees",
        [new("s1", "Trees need water and provide shade.", Role.Main)],
        [new("water", "s1", "Trees need water", ["water"]), new("shade", "s1", "Trees provide shade", ["shade"])],
        ["provide shade"], "Private model answer.");
    private static readonly Attempt Answer = new(Guid.NewGuid(), Trees.Id, 1, "timed", DateTimeOffset.UtcNow,
        DateTimeOffset.UtcNow, "Trees do not need water.", [], "Private notes", null, false);
    private static readonly Finding Water = new("water", "contradicted", "do not need water", "Câu này đảo nghĩa.");
    private static readonly Finding Shade = new("shade", "missing", "", "Thiếu ý bóng mát.");
    private static readonly Review Valid = new([Shade, Water], [], [], "Trees need water and provide shade.");

    private sealed class Client(Func<Task<string>> reply, string name = "Test") : IJsonLlmClient
    {
        public string ProviderName => name;
        public bool HasKey => true;
        public string Input = "";
        public Task<string> GenerateJsonAsync(string systemInstruction, string userText, object responseSchema,
            double? temperature = null, CancellationToken cancellationToken = default)
        {
            Input = userText;
            Assert.IsTrue(JsonSchemaConverter.ToStrict(responseSchema).ContainsKey("properties"));
            return reply();
        }
    }

    [TestMethod]
    public async Task HybridUsesTheDisplayedWritingRoutesInsteadOfTheGlobalClient()
    {
        var generator = new Client(() => throw new AssertFailedException("Unexpected generation request"), "Generate");
        var check = new Client(() => Task.FromResult(JsonSerializer.Serialize(Valid)), "Check");
        var settings = Core.AppSettings.Default with { AiRouting = new Core.AiRouting { Hybrid = true } };
        var router = new SwitchingJsonClient(() => Core.AiProvider.Gemini, new Dictionary<Core.AiProvider,IJsonLlmClient>
        {
            [Core.AiProvider.Gemini] = new Client(() => throw new AssertFailedException("Unexpected global request")),
            [Core.AiProvider.KiroCli] = generator,
            [Core.AiProvider.ClaudeCli] = check
        }, () => settings);
        Assert.AreEqual("Generate", new AiPteAuthor(router).Provider);
        var reviewer = new AiSwtReviewer(router);
        Assert.AreEqual("Check", reviewer.Provider);
        await reviewer.ReviewAsync(Trees, Answer, default);
        Assert.IsTrue(check.Input.Length > 0);
    }

    [TestMethod]
    public async Task ReviewsByIdAndSendsOnlyPassageIdeasAndAnswer()
    {
        var client = new Client(() => Task.FromResult(JsonSerializer.Serialize(Valid)));
        var reviewer = new AiSwtReviewer(client);
        Assert.IsTrue(reviewer.Available);
        Assert.AreEqual("Test", reviewer.Provider);
        var result = await reviewer.ReviewAsync(Trees, Answer, default);
        Assert.AreEqual("contradicted", result.Ideas.Single(i => i.IdeaId == "water").Status);
        using var data = JsonDocument.Parse(client.Input);
        Assert.AreEqual(3, data.RootElement.EnumerateObject().Count());
        Assert.AreEqual(Trees.Text, data.RootElement.GetProperty("passage").GetString());
        Assert.AreEqual(Answer.Answer, data.RootElement.GetProperty("answer").GetString());
        Assert.AreEqual(2, data.RootElement.GetProperty("ideas").GetArrayLength());
        Assert.IsFalse(client.Input.Contains("Private"));
    }

    [TestMethod]
    public async Task RejectsInvalidFindingsAndRewrites()
    {
        foreach (var invalid in new[]
        {
            Valid with { Ideas = [Water] },
            Valid with { Ideas = [Water, Water] },
            Valid with { Ideas = [Water, Shade with { IdeaId = "other" }] },
            Valid with { Ideas = [Water with { Evidence = "never need water" }, Shade] },
            Valid with { Ideas = [Water with { Evidence = "" }, Shade] },
            Valid with { Ideas = [Water, Shade with { Evidence = "Trees" }] },
            Valid with { Ideas = [Water with { Status = "wrong" }, Shade] },
            Valid with { Ideas = [Water with { HintVi = "" }, Shade] },
            Valid with { Grammar = [null!] },
            Valid with { Vocabulary = null! },
            Valid with { Rewrite = "Too short." }
        })
        {
            var reviewer = new AiSwtReviewer(new Client(() => Task.FromResult(JsonSerializer.Serialize(invalid))));
            await Assert.ThrowsExceptionAsync<InvalidDataException>(() => reviewer.ReviewAsync(Trees, Answer, default));
        }
    }

    [TestMethod]
    public async Task PropagatesTimeoutAndDiscardsLateResultsAfterCancellation()
    {
        var timeout = new AiSwtReviewer(new Client(() => throw new TimeoutException()));
        await Assert.ThrowsExceptionAsync<TimeoutException>(() => timeout.ReviewAsync(Trees, Answer, default));
        using var cts = new CancellationTokenSource();
        var reply = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = new AiSwtReviewer(new Client(() => reply.Task)).ReviewAsync(Trees, Answer, cts.Token);
        cts.Cancel();
        reply.SetResult(JsonSerializer.Serialize(Valid));
        await Assert.ThrowsExceptionAsync<OperationCanceledException>(() => pending);
    }
}
