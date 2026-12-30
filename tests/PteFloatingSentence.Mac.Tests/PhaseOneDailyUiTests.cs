using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Mac.Tests;

public sealed partial class SentenceWindowRenderTests
{
    [TestMethod]
    public void PhaseOneDailyPlanPausesAndUsesTextHintsOffline()
    {
        var list = new StudyList(Guid.NewGuid(), "Demo", 0, [new(Guid.NewGuid(), "Hello world.")]);
        var state = new AppSettings { StudyLists = [list], ActiveListId = list.Id };
        var run = new DailySessionController(new(), () => state, _ => Task.CompletedTask, WritingHistoryBook.InMemory());
        var page = new DailyPlanPage(run, null, null);
        page.Open();
        void Click(string label) => page.GetLogicalDescendants().OfType<Button>().Single(b => Equals(b.Content, label))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Click("10 min");
        Click("Start");
        Click("Pause");
        Click("Resume");
        Click("Text hints");
        Click("Pause");
        Click("Resume");
        Assert.IsTrue(page.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text?.Contains("H____ w____.") == true));
        page.GetLogicalDescendants().OfType<TextBox>().Single().Text = "Hello world";
        Click("Check");
        Click("Next");
        Assert.AreEqual(10, run.Session!.Minutes);
        Assert.AreEqual(DailyResult.WithHints, run.Session.Results.Single());
        Assert.IsNull(run.Session.Current);
    }
}

public sealed partial class SentenceWindowRenderTests
{
    private sealed class LoadingAudio : ISentenceAudioPlayback
    {
        public TaskCompletionSource Completion { get; } = new();
        public AudioPlaybackState State => new(true, false, null);
        public event Action<AudioPlaybackState>? StateChanged { add { } remove { } }
        public Task ToggleAsync(string text, string voice, double speed) => Completion.Task;
        public void Stop() => Completion.TrySetResult();
        public void Dispose() => Stop();
    }

    [TestMethod]
    public void PhaseOneCanPauseDuringLoading()
    {
        using var audio = new LoadingAudio();
        var list = new StudyList(Guid.NewGuid(), "Demo", 0, [new(Guid.NewGuid(), "Hello world.")]);
        var state = new AppSettings { StudyLists = [list], ActiveListId = list.Id };
        var run = new DailySessionController(new(), () => state, _ => Task.CompletedTask, WritingHistoryBook.InMemory());
        DailyScreen? screen = null;
        var presenter = new DailyPlanPresenter(run, audio, s => screen = s);
        presenter.Open();
        presenter.Choose("Start", "");
        presenter.Choose("Listen", "");
        presenter.Choose("Pause", "");
        Assert.IsTrue(audio.Completion.Task.IsCompleted);
        Assert.IsTrue(screen!.Commands.Contains("Resume"));
    }

    [TestMethod]
    public void PhaseOneExtraWordsNeedCorrection()
    {
        var list = new StudyList(Guid.NewGuid(), "Demo", 0, [new(Guid.NewGuid(), "Hello world.")]);
        var state = new AppSettings { StudyLists = [list], ActiveListId = list.Id };
        var run = new DailySessionController(new(), () => state, _ => Task.CompletedTask, WritingHistoryBook.InMemory());
        var presenter = new DailyPlanPresenter(run, null, _ => { });
        presenter.Open();
        presenter.Choose("Start", "");
        presenter.Choose("Check", "Hello world again.");
        presenter.Choose("Next", "");
        Assert.AreEqual(DailyResult.RetryListening, run.Session!.Results.Single());
    }

    [TestMethod]
    public void PhaseOneMixedPlanHandsOffToTrainerAndSkipsDeletedSentences()
    {
        var history = new WritingHistoryBook(new InMemoryWritingHistoryStore(new() { Mistakes = [TrainerMistake] }));
        var list = new StudyList(Guid.NewGuid(), "Demo", 0, [new(Guid.NewGuid(), "Hello world.")]);
        var state = new AppSettings { StudyLists = [list], ActiveListId = list.Id };
        var run = new DailySessionController(new(), () => state, _ => Task.CompletedTask, history);
        var page = new DailyPlanPage(run, null, null);
        page.Open();
        void Click(string label) => page.GetLogicalDescendants().OfType<Button>()
            .Single(b => Equals(b.Content, label) && b.IsVisible).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Click("Start");
        var input = page.GetLogicalDescendants().OfType<TextBox>().Single();
        input.Text = "deployed";
        Click("Check");
        Click("Try a new sentence");
        input.Text = "tested";
        Click("Check");
        state = new();
        Click("Next");
        CollectionAssert.AreEqual(new[] { DailyResult.Transfer, DailyResult.Skipped }, run.Session!.Results.ToArray());
        Assert.AreEqual(1, history.Current.TrainerReviews.Count);
    }
}
