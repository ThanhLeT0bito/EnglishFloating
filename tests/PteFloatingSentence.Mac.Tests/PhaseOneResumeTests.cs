using PteFloatingSentence.Core;
using PteFloatingSentence.Windows;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Mac.Tests;

[TestClass]
public sealed class PhaseOneResumeTests
{
    [TestMethod]
    public void CorruptSessionIsPreservedAndCanRestart()
    {
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(folder.FullName, "daily.json");
            File.WriteAllText(path, "{");
            var store = new DailySessionStore(path);
            Assert.IsNull(store.Load());
            Assert.IsTrue(File.Exists(path + ".invalid"));
            var first = new DailyItem(Guid.NewGuid(), DailyKind.Dictation, "s");
            var second = new DailyItem(Guid.NewGuid(), DailyKind.Card, "c");
            store.Save(new DailySession(new(2026, 12, 31), 5, [first, second]).Advance(DailyResult.Skipped));
            Assert.AreEqual(second, new DailySessionStore(path).Load()!.Current);
        }
        finally { folder.Delete(true); }
    }

    [TestMethod]
    public async Task SaveFailureAndRestartDoNotDoubleRate()
    {
        var deck = new CustomFlashcardDeck(Guid.NewGuid(), "B",
            [new(Guid.NewGuid(), "test", "test", null, "a trial", "a trial run")]);
        var settings = new AppSettings { CustomFlashcardDecks = [deck] };
        var store = new DailySessionStore();
        var history = WritingHistoryBook.InMemory();
        var first = new DailySessionController(store, () => settings, s =>
        {
            settings = s;
            throw new IOException("interrupted");
        }, history);
        first.Start(5);
        await Assert.ThrowsExceptionAsync<IOException>(() => first.RateAsync(FlashcardRating.Again));
        Assert.AreEqual(0, first.Session!.Cursor);
        var second = new DailySessionController(store, () => settings, s => { settings = s; return Task.CompletedTask; }, history);
        await second.RecoverAsync();
        Assert.AreEqual(1, second.Session!.Cursor);
        Assert.AreEqual(1, settings.FlashcardProgress.Single().ReviewCount);
        await second.RateAsync(FlashcardRating.Again);
        Assert.IsNull(second.Session.Current);
        Assert.AreEqual(2, settings.FlashcardProgress.Single().ReviewCount);
    }
}

[TestClass]
public class PhaseOneRecoveryTests
{
    [TestMethod]
    public void RepeatedWriteFailuresCanBeRetriedWithoutAdvancingTwice()
    {
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(folder.FullName, "daily.json");
            var run = new DailySessionController(new(path), () => new(), _ => Task.CompletedTask, WritingHistoryBook.InMemory());
            DailyScreen? screen = null;
            var presenter = new DailyPlanPresenter(run, null, s => screen = s);
            presenter.Open();
            presenter.Choose("Start", "");
            File.Delete(path);
            Directory.CreateDirectory(path);
            presenter.Choose("Skip", "");
            presenter.Choose("Retry save", "");
            Assert.AreEqual(0, run.Session!.Cursor);
            Directory.Delete(path);
            presenter.Choose("Retry save", "");
            Assert.AreEqual("Summary", screen!.Title);
            Assert.AreEqual(1, run.Session.Cursor);
        }
        finally { folder.Delete(true); }
    }

    [TestMethod]
    public async Task SettingsFlushReportsFailureUntilSuccessfulSave()
    {
        bool fail = true;
        var queue = new SettingsPersistenceQueue(_ => fail ? Task.FromException(new IOException()) : Task.CompletedTask);
        queue.Queue(new());
        await Assert.ThrowsExceptionAsync<IOException>(queue.FlushCheckedAsync);
        fail = false;
        queue.Queue(new());
        await queue.FlushCheckedAsync();
    }
}
