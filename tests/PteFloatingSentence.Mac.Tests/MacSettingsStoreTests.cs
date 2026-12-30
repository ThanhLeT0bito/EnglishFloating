using System.Globalization;
using PteFloatingSentence.Core;
using PteFloatingSentence.Mac.Infrastructure;

namespace PteFloatingSentence.Mac.Tests;

[TestClass]
public sealed class MacSettingsStoreTests
{
    [TestMethod]
    public async Task NativeLanguage_FollowsTheSystemOnlyForANewInstall()
    {
        var previous = CultureInfo.CurrentUICulture;
        var directory = Path.Combine(Path.GetTempPath(), $"EnglishFloating-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "settings.json");
        try
        {
            // CurrentUICulture flows with this test's execution context only, so parallel tests are unaffected.
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ko-KR");
            var store = new MacSettingsStore(path);
            Assert.AreEqual("ko", store.Load().NativeLanguage, "missing folder");
            Directory.CreateDirectory(directory);
            Assert.AreEqual("ko", store.Load().NativeLanguage, "missing file");
            Assert.AreEqual("ko", (await store.LoadAsync()).NativeLanguage, "missing file");

            await File.WriteAllTextAsync(path, "{");
            Assert.AreEqual("vi", store.Load().NativeLanguage, "corrupt file");
            Assert.AreEqual("vi", (await store.LoadAsync()).NativeLanguage, "corrupt file");

            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
            await store.SaveAsync(AppSettings.Default with { NativeLanguage = "ko" });
            Assert.AreEqual("ko", store.Load().NativeLanguage, "saved choice");
            Assert.AreEqual("ko", (await store.LoadAsync()).NativeLanguage, "saved choice");
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public void Load_MissingFile_ReturnsDefaultSettingsForSynchronousStartup()
    {
        var path = Path.Combine(Path.GetTempPath(), $"EnglishFloating-{Guid.NewGuid():N}.json");
        var actual = new MacSettingsStore(path).Load();
        Assert.AreNotEqual(Guid.Empty, actual.ActiveListId);
        Assert.IsFalse(actual.StudyLists[0].Sentences[0].Text.Contains("Right-click", StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public async Task LoadAsync_MissingFile_ReturnsDefaultSettings()
    {
        var path = Path.Combine(Path.GetTempPath(), $"EnglishFloating-{Guid.NewGuid():N}.json");
        var actual = await new MacSettingsStore(path).LoadAsync();
        Assert.AreEqual(AppSettings.Default.StudyLists.Count, actual.StudyLists.Count);
    }

    [TestMethod]
    public async Task SaveAndLoad_PreservesSentenceOrderAndPhrasing()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"EnglishFloating-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "settings.json");
        try
        {
            var sentence1 = new StudySentence(Guid.NewGuid(), "I usually go to the gym after work.", PhraseBreakAfterWordIndices: [7]);
            var sentence2 = new StudySentence(Guid.NewGuid(), "This is the second sentence.");
            var list = new StudyList(Guid.NewGuid(), "Day 1", 0, [sentence1, sentence2]);
            var settings = AppSettings.Default with { ActiveListId = list.Id, StudyLists = [list] };
            var store = new MacSettingsStore(path);

            await store.SaveAsync(settings);
            var actual = await store.LoadAsync();

            Assert.AreEqual(list.Id, actual.ActiveListId);
            Assert.AreEqual(sentence1.Id, actual.StudyLists[0].Sentences[0].Id);
            Assert.AreEqual(sentence2.Id, actual.StudyLists[0].Sentences[1].Id);
            CollectionAssert.AreEqual(new[] { 7 }, actual.StudyLists[0].Sentences[0].PhraseBreakAfterWordIndices.ToArray());
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    [TestMethod]
    public async Task SaveAndLoad_KeepsAThirtyWordSentence()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"EnglishFloating-{Guid.NewGuid():N}");
        try
        {
            var text = string.Join(' ', Enumerable.Range(1, 30).Select(i => $"word{i}")) + ".";
            var list = new StudyList(Guid.NewGuid(), "Day 1", 0, [new StudySentence(Guid.NewGuid(), text)]);
            var store = new MacSettingsStore(Path.Combine(directory, "settings.json"));

            await store.SaveAsync(AppSettings.Default with { ActiveListId = list.Id, StudyLists = [list] });
            var loaded = await store.LoadAsync();

            Assert.AreEqual(text, loaded.StudyLists[0].Sentences[0].Text);
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    [TestMethod]
    public async Task LoadAsync_MalformedJson_ReturnsDefaultSettings()
    {
        var path = Path.Combine(Path.GetTempPath(), $"EnglishFloating-{Guid.NewGuid():N}.json");
        try
        {
            await File.WriteAllTextAsync(path, "{broken");
            var actual = await new MacSettingsStore(path).LoadAsync();
            Assert.AreEqual(AppSettings.Default.StudyLists.Count, actual.StudyLists.Count);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [TestMethod]
    public async Task LoadAsync_InvalidDisplayValues_NormalizesToDefaults()
    {
        var path = Path.Combine(Path.GetTempPath(), $"EnglishFloating-{Guid.NewGuid():N}.json");
        try
        {
            var broken = AppSettings.Default with
            {
                FontSize = 999,
                BackgroundOpacity = -5,
                TextColor = "not-a-color",
                PracticeAudioDelaySeconds = 99
            };
            await File.WriteAllTextAsync(path, System.Text.Json.JsonSerializer.Serialize(broken));

            var actual = await new MacSettingsStore(path).LoadAsync();

            Assert.AreEqual(AppSettings.Default.FontSize, actual.FontSize);
            Assert.AreEqual(AppSettings.Default.BackgroundOpacity, actual.BackgroundOpacity);
            Assert.AreEqual(AppSettings.Default.TextColor, actual.TextColor);
            Assert.AreEqual(PracticeAudioDelay.Normalize(99), actual.PracticeAudioDelaySeconds);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [TestMethod]
    public async Task SaveAndLoad_SixDigitHexColor_NormalizesToOpaqueEightDigitHex()
    {
        var path = Path.Combine(Path.GetTempPath(), $"EnglishFloating-{Guid.NewGuid():N}.json");
        try
        {
            var store = new MacSettingsStore(path);
            await store.SaveAsync(AppSettings.Default with { TextColor = "#38bdf8" });

            var actual = await store.LoadAsync();

            Assert.AreEqual("#FF38BDF8", actual.TextColor);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [TestMethod]
    public async Task MacAudioPlayer_PlayAfterDispose_ThrowsObjectDisposed()
    {
        var player = new MacAudioPlayer();
        player.Dispose();
        player.Stop(); // idempotent

        await Assert.ThrowsExceptionAsync<ObjectDisposedException>(
            () => player.PlayFileAsync("/tmp/nonexistent.mp3", () => { }, _ => { }));
    }
}
