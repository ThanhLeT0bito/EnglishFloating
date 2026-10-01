using PteFloatingSentence.Core;
using PteFloatingSentence.Mac.Infrastructure;

namespace PteFloatingSentence.Mac.Tests;

[TestClass]
public sealed class MacSettingsStoreTests
{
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
            var list = new StudyList(Guid.NewGuid(), "Day 1", 10, 0, [sentence1, sentence2]);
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
}
