using System.Globalization;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows.Tests;

[TestClass]
public class JsonSettingsStoreTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task LoadAsync_NativeLanguage_FollowsTheSystemOnlyForANewInstall()
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            // CurrentUICulture flows with this test's execution context only, so parallel tests are unaffected.
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ko-KR");
            var path = CreateSettingsPath();
            var store = new JsonSettingsStore(path);
            Assert.AreEqual("ko", (await store.LoadAsync()).NativeLanguage, "missing file");
            var missingFolder = new JsonSettingsStore(Path.Combine(path + "-missing", "settings.json"));
            Assert.AreEqual("ko", (await missingFolder.LoadAsync()).NativeLanguage, "missing folder");

            await File.WriteAllTextAsync(path, "{");
            Assert.AreEqual("vi", (await store.LoadAsync()).NativeLanguage, "corrupt file");
            await File.WriteAllTextAsync(path, "{\"Version\":2}");
            Assert.AreEqual("vi", (await store.LoadAsync()).NativeLanguage, "settings saved before the choice existed");

            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
            await store.SaveAsync(AppSettings.Default with { NativeLanguage = "ko" });
            Assert.AreEqual("ko", (await store.LoadAsync()).NativeLanguage, "saved choice");
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [TestMethod]
    public async Task SaveAndLoad_KeepsAThirtyWordSentence()
    {
        var text = string.Join(' ', Enumerable.Range(1, 30).Select(i => $"word{i}")) + ".";
        var list = new StudyList(Guid.NewGuid(), "Day 1", 0, [new StudySentence(Guid.NewGuid(), text)]);
        var store = new JsonSettingsStore(CreateSettingsPath());

        await store.SaveAsync(AppSettings.Default with { ActiveListId = list.Id, StudyLists = [list] });
        var loaded = await store.LoadAsync();

        Assert.AreEqual(text, loaded.StudyLists[0].Sentences[0].Text);
    }

    [TestMethod]
    public async Task LoadAsync_LegacySettings_DefaultsLaunchAtWindowsSignInToTrue()
    {
        var path = CreateSettingsPath();
        var store = new JsonSettingsStore(path);
        await File.WriteAllTextAsync(path, "{\"Version\":2,\"Sentence\":\"Legacy\"}");

        var loaded = await store.LoadAsync();

        Assert.IsTrue(loaded.LaunchAtWindowsSignIn);
    }

    [TestMethod]
    public async Task LoadAsync_LegacySettings_DefaultsToGemini()
    {
        var path = CreateSettingsPath();
        var store = new JsonSettingsStore(path);
        await File.WriteAllTextAsync(path, "{\"Version\":2,\"Sentence\":\"Legacy\",\"GeminiApiKeyConfigured\":true}");

        var loaded = await store.LoadAsync();

        Assert.AreEqual(AiProvider.Gemini, loaded.AiProvider);
        Assert.IsTrue(loaded.GeminiApiKeyConfigured);
        Assert.IsFalse(loaded.GroqApiKeyConfigured);
    }

    [TestMethod]
    public async Task SaveAsync_RoundTripsAiProviderAndNormalizesUnknownValue()
    {
        var path = CreateSettingsPath();
        var store = new JsonSettingsStore(path);

        await store.SaveAsync(AppSettings.Default with { AiProvider = AiProvider.Groq, GroqApiKeyConfigured = true });
        var loaded = await store.LoadAsync();
        await File.WriteAllTextAsync(path, "{\"Version\":2,\"Sentence\":\"Legacy\",\"AiProvider\":7}");
        var unknown = await store.LoadAsync();

        Assert.AreEqual(AiProvider.Groq, loaded.AiProvider);
        Assert.IsTrue(loaded.GroqApiKeyConfigured);
        Assert.AreEqual(AiProvider.Gemini, unknown.AiProvider);
        Assert.IsFalse(File.ReadAllText(path).Contains("gsk-"));
    }

    [TestMethod]
    public async Task LoadAsync_LegacySettings_DefaultsWritingPreferences()
    {
        var path = CreateSettingsPath();
        var store = new JsonSettingsStore(path);
        await File.WriteAllTextAsync(path, "{\"Version\":2,\"Sentence\":\"Legacy\"}");

        var loaded = await store.LoadAsync();

        Assert.AreEqual(0, loaded.CustomWritingTopics.Count);
        Assert.AreEqual(0, loaded.SelectedWritingTopicKeys.Count);
        Assert.AreEqual(WritingLevel.Medium, loaded.WritingLevel);
        Assert.AreEqual(WritingExplanationLanguage.English, loaded.WritingExplanationLanguage);
    }

    [TestMethod]
    public async Task SaveAsync_KeepsMeaningsOfOtherLanguagesWhileTheLearnerUsesVietnamese()
    {
        var store = new JsonSettingsStore(CreateSettingsPath());
        MeaningTranslation[] meanings =
        [
            new("ko", "apply", "To ask for a job.", "지원하다"),
            new("zh-Hant", "apply", "To ask for a job.", "申請")
        ];

        await store.SaveAsync(AppSettings.Default with { NativeLanguage = "vi", MeaningTranslations = meanings });
        var loaded = await store.LoadAsync();

        Assert.AreEqual("vi", loaded.NativeLanguage);
        CollectionAssert.AreEqual(meanings, loaded.MeaningTranslations.ToArray());
    }

    [TestMethod]
    public async Task SaveAsync_RoundTripsWritingPreferences()
    {
        var path = CreateSettingsPath();
        var store = new JsonSettingsStore(path);
        var (settings, _) = WritingTopicRules.AddCustom(AppSettings.Default, "Job interviews");
        var key = settings.CustomWritingTopics.Single().Key;
        settings = WritingTopicRules.ToggleSelection(settings, key);
        settings = WritingTopicRules.ToggleSelection(settings, "it-work") with
        {
            WritingLevel = WritingLevel.Easy,
            WritingExplanationLanguage = WritingExplanationLanguage.Native
        };

        await store.SaveAsync(settings);
        var loaded = await store.LoadAsync();

        Assert.AreEqual(new WritingTopic(key, "Job interviews"), loaded.CustomWritingTopics.Single());
        CollectionAssert.AreEqual(new[] { key, "it-work" }, loaded.SelectedWritingTopicKeys.ToArray());
        Assert.AreEqual(WritingLevel.Easy, loaded.WritingLevel);
        Assert.AreEqual(WritingExplanationLanguage.Native, loaded.WritingExplanationLanguage);
    }

    [TestMethod]
    public async Task LoadAsync_DropsUnknownWritingTopicSelection()
    {
        var path = CreateSettingsPath();
        var store = new JsonSettingsStore(path);
        await File.WriteAllTextAsync(path, """
            {"Version":2,"Sentence":"Legacy","SelectedWritingTopicKeys":["it-work","custom:gone"],"WritingLevel":2}
            """);

        var loaded = await store.LoadAsync();

        CollectionAssert.AreEqual(new[] { "it-work" }, loaded.SelectedWritingTopicKeys.ToArray());
        Assert.AreEqual(WritingLevel.Hard, loaded.WritingLevel);
    }

    [TestMethod]
    public async Task LoadAsync_LegacySettings_DefaultsPracticeModeToTextHints()
    {
        var path = CreateSettingsPath();
        var store = new JsonSettingsStore(path);
        await File.WriteAllTextAsync(path, "{\"Version\":2,\"Sentence\":\"Legacy\"}");

        var loaded = await store.LoadAsync();

        Assert.AreEqual(PracticeMode.TextHints, loaded.PracticeMode);
    }

    [TestMethod]
    public async Task LoadAsync_LegacyTtsCacheLimit_IgnoresUnknownFieldAndRetainsVoiceAndSpeed()
    {
        var path = CreateSettingsPath();
        var store = new JsonSettingsStore(path);
        await File.WriteAllTextAsync(path, """
            {"Version":2,"Sentence":"Legacy sentence.","TtsVoice":"en-AU-NatashaNeural","TtsSpeed":1.1,"TtsMaxCacheSizeBytes":52428800}
            """);

        var loaded = await store.LoadAsync();

        Assert.AreEqual("en-AU-NatashaNeural", loaded.TtsVoice);
        Assert.AreEqual(1.1, loaded.TtsSpeed);
        Assert.IsNull(typeof(AppSettings).GetProperty("TtsMaxCacheSizeBytes"));
    }

    [TestMethod]
    public async Task LoadAsync_ReturnsNormalizedVersion2Settings_AfterSaveAsync()
    {
        var path = CreateSettingsPath();
        var store = new JsonSettingsStore(path);
        var saved = AppSettings.Default with { Sentence = "Practice makes progress.", FontSize = 42 };

        await store.SaveAsync(saved);

        var loaded = await store.LoadAsync();

        Assert.AreEqual(2, loaded.Version);
        Assert.AreEqual(saved.Sentence, loaded.Sentence);
        Assert.AreEqual(saved.FontSize, loaded.FontSize);
        Assert.AreEqual(saved.ActiveListId, loaded.ActiveListId);
        Assert.AreEqual(saved.StudyLists.Single().Sentences.Single().Text, loaded.StudyLists.Single().Sentences.Single().Text);
    }

    [TestMethod]
    public async Task LoadAndSaveAsync_PreservesPreviouslySavedPunctuationOnlyVersion2Sentence()
    {
        var path = CreateSettingsPath();
        var store = new JsonSettingsStore(path);
        await File.WriteAllTextAsync(path, """
            {
              "Version": 2,
              "Sentence": "!!!",
              "StudyLists": [{
                "Id": "11111111-1111-1111-1111-111111111111",
                "Name": "Legacy",
                "TargetSentenceCount": 1,
                "CurrentSentenceIndex": 0,
                "Sentences": [{"Id": "22222222-2222-2222-2222-222222222222", "Text": "!!!"}]
              }],
              "ActiveListId": "11111111-1111-1111-1111-111111111111"
            }
            """);

        var loaded = await store.LoadAsync();
        Assert.AreEqual("!!!", loaded.Sentence);
        Assert.AreEqual("!!!", loaded.StudyLists.Single().Sentences.Single().Text);

        await store.SaveAsync(loaded);
        var reloaded = await store.LoadAsync();
        Assert.AreEqual("!!!", reloaded.Sentence);
        Assert.AreEqual("!!!", reloaded.StudyLists.Single().Sentences.Single().Text);
    }

    [TestMethod]
    public async Task LoadAsync_ReturnsDefaults_WhenFileContainsInvalidJson()
    {
        var path = CreateSettingsPath();
        var store = new JsonSettingsStore(path);
        await File.WriteAllTextAsync(path, "not-json");

        var loaded = await store.LoadAsync();

        Assert.AreEqual(2, loaded.Version);
        Assert.AreEqual("Right-click this sentence to open Settings.", loaded.Sentence);
        Assert.AreEqual(1, loaded.StudyLists.Count);
    }

    [TestMethod]
    public async Task LoadAsync_NormalizesEachInvalidFieldIndependently()
    {
        var path = CreateSettingsPath();
        var store = new JsonSettingsStore(path);
        await File.WriteAllTextAsync(path, """
            {
              "Version": 2,
              "Sentence": " ",
              "FontSize": 97,
              "TextColor": "blue",
              "BackgroundOpacity": 2,
              "Left": 321,
              "Top": 654
            }
            """);

        var settings = await store.LoadAsync();

        Assert.AreEqual(2, settings.Version);
        Assert.AreEqual(AppSettings.Default.Sentence, settings.Sentence);
        Assert.AreEqual(AppSettings.Default.FontSize, settings.FontSize);
        Assert.AreEqual(AppSettings.Default.TextColor, settings.TextColor);
        Assert.AreEqual(AppSettings.Default.BackgroundOpacity, settings.BackgroundOpacity);
        Assert.AreEqual(321d, settings.Left);
        Assert.AreEqual(654d, settings.Top);
    }

    [TestMethod]
    public async Task LoadAsync_UsesDefaultColor_WhenStoredColorIsNull()
    {
        var path = CreateSettingsPath();
        var store = new JsonSettingsStore(path);
        await File.WriteAllTextAsync(path, """
            {
              "Sentence": "Steady practice builds confidence.",
              "TextColor": null
            }
            """);

        var settings = await store.LoadAsync();

        Assert.AreEqual("Steady practice builds confidence.", settings.Sentence);
        Assert.AreEqual(AppSettings.Default.TextColor, settings.TextColor);
    }

    [TestMethod]
    public async Task LoadAsync_MigratesVersion1SettingsToAStudyList()
    {
        var path = CreateSettingsPath();
        var store = new JsonSettingsStore(path);
        await File.WriteAllTextAsync(path, """
            {
              "Sentence": "Legacy text.",
              "FontSize": 42,
              "TextColor": "#FFAABBCC",
              "BackgroundOpacity": 0.6,
              "Left": 321,
              "Top": 654
            }
            """);

        var loaded = await store.LoadAsync();

        Assert.AreEqual(2, loaded.Version);
        Assert.AreEqual("My first list", loaded.StudyLists.Single().Name);
        Assert.AreEqual("Legacy text.", loaded.StudyLists.Single().Sentences.Single().Text);
        Assert.AreEqual(42d, loaded.FontSize);
        Assert.AreEqual("#FFAABBCC", loaded.TextColor);
        Assert.AreEqual(0.6d, loaded.BackgroundOpacity);
        Assert.AreEqual(321d, loaded.Left);
        Assert.AreEqual(654d, loaded.Top);
        Assert.IsTrue(loaded.ShowSentenceOverlay);
        Assert.IsTrue(loaded.ShowVocabularyCards);
    }

    [TestMethod]
    public async Task LoadAsync_RepairsInvalidVersion2ListFieldsWithSafeDefaults()
    {
        var path = CreateSettingsPath();
        var store = new JsonSettingsStore(path);
        await File.WriteAllTextAsync(path, """
            {
              "Version": 2,
              "Sentence": "Valid root sentence.",
              "StudyLists": [
                {
                  "Id": "00000000-0000-0000-0000-000000000000",
                  "Name": " ",
                  "TargetSentenceCount": 0,
                  "CurrentSentenceIndex": 5,
                  "Sentences": [
                    {
                      "Id": "00000000-0000-0000-0000-000000000000",
                      "Text": " "
                    }
                  ]
                }
              ]
            }
            """);

        var loaded = await store.LoadAsync();
        var list = loaded.StudyLists.Single();

        Assert.AreEqual("My first list", list.Name);
        Assert.AreEqual("Right-click this sentence to open Settings.", list.Sentences.Single().Text);
        Assert.AreNotEqual(Guid.Empty, list.Id);
        Assert.AreNotEqual(Guid.Empty, list.Sentences.Single().Id);
        Assert.AreEqual(0, list.CurrentSentenceIndex);
    }

    [TestMethod]
    public async Task LoadAsync_MissingVersion2ListsWithBlankRoot_CreatesValidDefaultList()
    {
        var path = CreateSettingsPath();
        var store = new JsonSettingsStore(path);
        await File.WriteAllTextAsync(path, """
            {
              "Version": 2,
              "Sentence": " ",
              "StudyLists": []
            }
            """);

        var loaded = await store.LoadAsync();
        var list = loaded.StudyLists.Single();

        Assert.AreEqual("Right-click this sentence to open Settings.", loaded.Sentence);
        Assert.AreEqual("My first list", list.Name);
        Assert.AreEqual("Right-click this sentence to open Settings.", list.Sentences.Single().Text);
        Assert.IsTrue(SentenceValidator.Validate(list.Sentences.Single().Text).IsValid);
    }

    [TestMethod]
    public async Task SaveAsync_RoundTripsNormalizedVersion2StudyLists()
    {
        var path = CreateSettingsPath();
        var store = new JsonSettingsStore(path);
        var first = new StudyList(
            Guid.NewGuid(),
            "First",
            0,
            [new StudySentence(Guid.NewGuid(), "First sentence.")]);
        var second = new StudyList(
            Guid.NewGuid(),
            "Second",
            1,
            [new StudySentence(Guid.NewGuid(), "Completed sentence.", true), new StudySentence(Guid.NewGuid(), "Second sentence.")]);
        var saved = new AppSettings
        {
            Version = 2,
            Sentence = "Second sentence.",
            ActiveListId = second.Id,
            StudyLists = [first, second]
        };

        await store.SaveAsync(saved);

        var roundTripped = await store.LoadAsync();

        Assert.AreEqual(2, roundTripped.Version);
        Assert.AreEqual(2, roundTripped.StudyLists.Count);
        Assert.AreEqual(0, roundTripped.StudyLists[0].CurrentSentenceIndex);
        Assert.AreEqual(1, roundTripped.StudyLists[1].CurrentSentenceIndex);
        Assert.AreEqual(second.Id, roundTripped.ActiveListId);
        Assert.IsTrue(roundTripped.StudyLists[1].Sentences[0].IsCompleted);
        StringAssert.Contains(await File.ReadAllTextAsync(path), "\n");
    }

    [TestMethod]
    public async Task SaveAsync_WritesVersion2JsonForNonNormalizedSettings()
    {
        var path = CreateSettingsPath();
        var store = new JsonSettingsStore(path);
        var list = new StudyList(Guid.NewGuid(), "Practice", 0, [new StudySentence(Guid.NewGuid(), "Sentence.")]);
        var settings = new AppSettings
        {
            Version = 8,
            Sentence = "Sentence.",
            ActiveListId = list.Id,
            StudyLists = [list]
        };

        await store.SaveAsync(settings);

        using var document = System.Text.Json.JsonDocument.Parse(await File.ReadAllTextAsync(path));
        Assert.AreEqual(2, document.RootElement.GetProperty("Version").GetInt32());
    }

    [TestMethod]
    public async Task LoadAsync_OldSettingsWithoutVocabulary_LoadsWithEmptyVocabulary()
    {
        var path = CreateSettingsPath();
        var store = new JsonSettingsStore(path);
        await File.WriteAllTextAsync(path, """
            {
              "Version": 2,
              "Sentence": "Old sentence.",
              "StudyLists": [
                {
                  "Id": "11111111-1111-1111-1111-111111111111",
                  "Name": "Legacy List",
                  "TargetSentenceCount": 5,
                  "CurrentSentenceIndex": 0,
                  "Sentences": [
                    {
                      "Id": "22222222-2222-2222-2222-222222222222",
                      "Text": "Sentence without vocabulary."
                    }
                  ]
                }
              ]
            }
            """);

        var loaded = await store.LoadAsync();
        var sentence = loaded.StudyLists.Single().Sentences.Single();

        Assert.IsNotNull(sentence.Vocabulary);
        Assert.AreEqual(0, sentence.Vocabulary.Count);
    }

    [TestMethod]
    public async Task SaveAsync_RoundTripsVocabularyItems_WithStatusAndIsHidden()
    {
        var path = CreateSettingsPath();
        var store = new JsonSettingsStore(path);
        var vocabItem = new VocabularyItem(
            Id: Guid.NewGuid(),
            Phrase: "take into account",
            NormalizedPhrase: "take into account",
            Meaning: "To consider something.",
            Example: "We must take into account all costs.",
            PronunciationIpa: "/teɪk ˈɪntuː əˈkaʊnt/",
            Status: VocabularyStatus.Ready,
            IsHidden: true,
            LastError: null);

        var sentence = new StudySentence(
            Guid.NewGuid(),
            "We must take into account all factors.",
            IsCompleted: false,
            Vocabulary: [vocabItem]);

        var list = new StudyList(Guid.NewGuid(), "List with Vocab", 0, [sentence]);
        var settings = new AppSettings
        {
            Version = 2,
            Sentence = sentence.Text,
            ActiveListId = list.Id,
            StudyLists = [list],
            GeminiApiKeyConfigured = true
        };

        await store.SaveAsync(settings);

        var loaded = await store.LoadAsync();
        var loadedSentence = loaded.StudyLists.Single().Sentences.Single();

        Assert.IsTrue(loaded.GeminiApiKeyConfigured);
        Assert.AreEqual(1, loadedSentence.Vocabulary.Count);
        var loadedVocab = loadedSentence.Vocabulary[0];
        Assert.AreEqual(vocabItem.Id, loadedVocab.Id);
        Assert.AreEqual(vocabItem.Phrase, loadedVocab.Phrase);
        Assert.AreEqual(vocabItem.NormalizedPhrase, loadedVocab.NormalizedPhrase);
        Assert.AreEqual(vocabItem.Meaning, loadedVocab.Meaning);
        Assert.AreEqual(vocabItem.Example, loadedVocab.Example);
        Assert.AreEqual(vocabItem.PronunciationIpa, loadedVocab.PronunciationIpa);
        Assert.AreEqual(VocabularyStatus.Ready, loadedVocab.Status);
        Assert.IsTrue(loadedVocab.IsHidden);
    }

    [TestMethod]
    public async Task SaveAsync_SerializedJsonContainsNoPlaintextApiKey()
    {
        var path = CreateSettingsPath();
        var store = new JsonSettingsStore(path);
        var settings = AppSettings.Default with { GeminiApiKeyConfigured = true };

        await store.SaveAsync(settings);

        var rawJson = await File.ReadAllTextAsync(path);
        StringAssert.DoesNotMatch(rawJson, new System.Text.RegularExpressions.Regex(@"""(Gemini)?ApiKey""\s*:\s*""[^""]+"""));
        // Ensure GeminiApiKeyConfigured is stored without any secret key property
        using var doc = System.Text.Json.JsonDocument.Parse(rawJson);
        Assert.IsTrue(doc.RootElement.GetProperty("GeminiApiKeyConfigured").GetBoolean());
        Assert.IsFalse(doc.RootElement.TryGetProperty("ApiKey", out _));
        Assert.IsFalse(doc.RootElement.TryGetProperty("GeminiApiKey", out _));
    }

    [TestMethod]
    public async Task LoadAsync_OldSettingsWithoutDisplayPreferences_DefaultsBothToTrue()
    {
        var path = CreateSettingsPath();
        var store = new JsonSettingsStore(path);
        await File.WriteAllTextAsync(path, """
            {
              "Version": 2,
              "Sentence": "Legacy text without display settings."
            }
            """);

        var loaded = await store.LoadAsync();

        Assert.IsTrue(loaded.ShowSentenceOverlay);
        Assert.IsTrue(loaded.ShowVocabularyCards);
    }

    [TestMethod]
    public async Task SaveAsync_RoundTripsDisplayPreferences()
    {
        var path = CreateSettingsPath();
        var store = new JsonSettingsStore(path);
        var settings = AppSettings.Default with
        {
            ShowSentenceOverlay = false,
            ShowVocabularyCards = false
        };

        await store.SaveAsync(settings);
        var loaded = await store.LoadAsync();

        Assert.IsFalse(loaded.ShowSentenceOverlay);
        Assert.IsFalse(loaded.ShowVocabularyCards);
    }

    [TestMethod]
    public async Task SaveAsync_RoundTripsAllVisibilityCombinations()
    {
        var combinations = new[]
        {
            (Sentence: true, Cards: true),
            (Sentence: true, Cards: false),
            (Sentence: false, Cards: true),
            (Sentence: false, Cards: false)
        };

        foreach (var combo in combinations)
        {
            var path = CreateSettingsPath();
            var store = new JsonSettingsStore(path);
            var settings = AppSettings.Default with
            {
                ShowSentenceOverlay = combo.Sentence,
                ShowVocabularyCards = combo.Cards
            };

            await store.SaveAsync(settings);
            var loaded = await store.LoadAsync();

            Assert.AreEqual(combo.Sentence, loaded.ShowSentenceOverlay, $"Failed for combination: sentence={combo.Sentence}, cards={combo.Cards}");
            Assert.AreEqual(combo.Cards, loaded.ShowVocabularyCards, $"Failed for combination: sentence={combo.Cards}, cards={combo.Cards}");
        }
    }

    [TestMethod]
    public async Task SaveAsync_RoundTripsSentenceCompletionState()
    {
        var path = CreateSettingsPath();
        var store = new JsonSettingsStore(path);
        var s1 = new StudySentence(Guid.NewGuid(), "Completed sentence.", IsCompleted: true);
        var s2 = new StudySentence(Guid.NewGuid(), "Incomplete sentence.", IsCompleted: false);
        var list = new StudyList(Guid.NewGuid(), "List", 0, [s1, s2]);
        var settings = AppSettings.Default with
        {
            StudyLists = [list],
            ActiveListId = list.Id
        };

        await store.SaveAsync(settings);
        var loaded = await store.LoadAsync();

        Assert.IsTrue(loaded.StudyLists[0].Sentences[0].IsCompleted);
        Assert.IsFalse(loaded.StudyLists[0].Sentences[1].IsCompleted);
    }

    private string CreateSettingsPath()
    {
        var directory = Path.Combine(TestContext.TestRunDirectory!, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return Path.Combine(directory, "settings.json");
    }
}

