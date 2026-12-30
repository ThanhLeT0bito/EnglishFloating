using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using PteFloatingSentence.Core;
using PteFloatingSentence.Core.Pte;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows.Tests;

/// <summary>Records what would be sent to the AI, then fails so no answer has to be faked.</summary>
internal sealed class RecordingClient : IJsonLlmClient
{
    public List<(string System, string Data, string Schema)> Calls { get; } = [];
    public string ProviderName => "Recorder";
    public bool HasKey => true;

    public Task<string> GenerateJsonAsync(string systemInstruction, string userText, object responseSchema,
        double? temperature = null, CancellationToken cancellationToken = default)
    {
        Calls.Add((systemInstruction, userText, JsonSerializer.Serialize(responseSchema)));
        throw new InvalidOperationException("recorded");
    }

    public static async Task<(string System, string Data, string Schema)> Capture(Func<RecordingClient, Task> call)
    {
        var client = new RecordingClient();
        try { await call(client); }
        catch (InvalidOperationException error) when (error.Message == "recorded") { }
        return client.Calls.Single();
    }
}

[TestClass]
public sealed class VietnamesePromptGoldenTests
{
    private const WritingExplanationLanguage En = WritingExplanationLanguage.English;
    private const WritingExplanationLanguage Vi = (WritingExplanationLanguage)1; // the number survives the rename

    [TestMethod]
    public async Task VietnamesePromptsAreUnchanged()
    {
        // The meeting summary prompt prints a date in the current culture and local time; pin both.
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var recordedAt = new DateTimeOffset(new DateTime(2026, 1, 2, 3, 4, 0, DateTimeKind.Local));

        var actual = new SortedDictionary<string, string[]>(StringComparer.Ordinal);
        async Task Add(string name, Func<RecordingClient, Task> call)
        {
            var (system, data, schema) = await RecordingClient.Capture(call);
            actual.Add(name, [system.ReplaceLineEndings("\n"), data.ReplaceLineEndings("\n"), schema]);
        }

        foreach (var language in new[] { En, Vi })
        foreach (var level in Enum.GetValues<WritingLevel>())
        {
            var key = $"{(int)language}/{level}";
            foreach (var mode in WritingModes.All.Where(m => m != WritingPracticeMode.Dictation))
            {
                var prompt = new WritingPrompt("Tôi đi làm.", "I go to work.", "Daily life", level, WritingTips.Empty)
                {
                    Mode = mode, SourceEnglish = "I work.\nI am busy.", Instruction = "because"
                };
                await Add($"generate/{mode}/{key}", c => new AiWritingCoach(c).GenerateAsync(
                    new WritingRequest(["Daily life"], level, language, ["Câu cũ."]) { Mode = mode }));
                await Add($"check/{mode}/{key}", c => new AiWritingCoach(c).CheckAsync(prompt, "My answer here.", language));
            }

            var topic = new WritingTopic("daily-life", "Daily life");
            await Add($"pte-generate/{key}", c => new AiPteWritingCoach(c).GenerateAsync(new PteGenerateRequest(topic, level, language, ["Old"])));
            await Add($"pte-review/{key}", c => new AiPteWritingCoach(c).ReviewAsync(
                new PteTask { Level = level, Title = "T", Situation = "S", Points = ["P"] }, "I go home.", language));
        }

        var analysed = new WritingPrompt("Tôi đi làm.", "I go to work.", "Daily life", WritingLevel.Easy, WritingTips.Empty);
        var feedback = new WritingFeedback(80, WritingVerdict.Almost, "I go to work.", null, "Ok.", []);
        var passage = Catalog.Seeds[0];
        var attempt = new Attempt(Guid.Empty, passage.Id, passage.Revision, "swt", default, null, "An answer.", [], "", null, false);
        var meeting = new TranscriptRecording(Guid.Empty, "Standup", recordedAt, 5,
            [new TranscriptLine(TranscriptSource.Microphone, 0, "We ship on Friday.", 0, 2, true)]);
        var talk = new ConversationRecord(Guid.Empty, "n", "Cafe", "A2", default,
            [new ConversationTurn(ConversationRole.Assistant, "Tea or coffee?")]);
        foreach (var language in new[] { En, Vi })
        {
            await Add($"analysis/{(int)language}", c => new AiWritingCoach(c).AnalyzeAsync(analysed, "I go work.", feedback, language, default));
            await Add($"grammar/{(int)language}", c => new AiGrammarTutor(c).CreateLessonAsync(GrammarTopics.Find("present-simple")!, language));
        }

        await Add("swt", c => new AiSwtReviewer(c).ReviewAsync(passage, attempt, default));
        await Add("meeting/explain", c => new AiTranscriptAssistant(c).ExplainAsync("touch base", "Let's touch base.", default));
        await Add("meeting/translate", c => new AiTranscriptAssistant(c).TranslateToVietnameseAsync(["Hello."], default));
        await Add("meeting/hint", c => new AiTranscriptAssistant(c).SuggestReplyAsync(talk, default));
        await Add("meeting/reply", c => new AiTranscriptAssistant(c).ReplyAsync("Cafe", "A2", talk.Turns, "Tea please", default));
        await Add("meeting/open", c => new AiTranscriptAssistant(c).OpenConversationAsync("Cafe", "A2", default));
        await Add("meeting/summary", c => new AiTranscriptAssistant(c).SummarizeAsync(meeting, default));
        actual.Add("grammar/hash", [GrammarHash(En), GrammarHash(Vi)]);

        var json = JsonSerializer.Serialize(actual, new JsonSerializerOptions { WriteIndented = true });
        if (Environment.GetEnvironmentVariable("UPDATE_GOLDENS") == "1")
        {
            File.WriteAllText(SourcePath(), json);
            Assert.Inconclusive("Goldens written. Unset UPDATE_GOLDENS and run again.");
        }

        var expected = JsonSerializer.Deserialize<Dictionary<string, string[]>>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Goldens", "vi-prompts.json")))!;
        CollectionAssert.AreEquivalent(expected.Keys.ToArray(), actual.Keys.ToArray());
        foreach (var (name, parts) in expected)
            CollectionAssert.AreEqual(parts, actual[name], name);
    }

    private static string GrammarHash(WritingExplanationLanguage language)
    {
        var router = new SwitchingJsonClient(() => AiProvider.Gemini,
            new Dictionary<AiProvider, IJsonLlmClient> { [AiProvider.Gemini] = new RecordingClient() }, () => AppSettings.Default);
        return new AiGrammarTutor(router).RequestHash(GrammarTopics.Find("present-simple")!, language)!;
    }

    private static string SourcePath([CallerFilePath] string file = "") =>
        Path.Combine(Path.GetDirectoryName(file)!, "Goldens", "vi-prompts.json");
}
