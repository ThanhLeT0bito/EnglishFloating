using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Mac.Tests;

public sealed partial class SentenceWindowRenderTests
{
    private sealed class ReflexAudio : ISentenceAudioPlayback
    {
        public double Speed { get; private set; }
        public string? LastText { get; private set; }
        public AudioPlaybackState State => new(false, false, null);
        public event Action<AudioPlaybackState>? StateChanged { add { } remove { } }
        public Task ToggleAsync(string text, string voice, double speed) { LastText = text; Speed = speed; return Task.CompletedTask; }
        public void Stop() => LastText = null;
        public void Dispose() => Stop();
    }

    [TestMethod]
    public void ReflexPreservesDailySessionAndOnlyPlaysModelAnswer()
    {
        using var audio = new ReflexAudio();
        var store = new DailySessionStore();
        var run = new DailySessionController(store, () => new(), _ => AssertSaveNotExpected(), WritingHistoryBook.InMemory());
        static Task AssertSaveNotExpected() => throw new InvalidOperationException("Unexpected settings write");
        run.Start(10);
        var before = store.Load();
        var page = new DailyPlanPage(run, audio, null);
        page.Open();
        void Click(string label) => page.GetLogicalDescendants().OfType<Button>().Single(b => Equals(b.Content, label))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        TextBox Answer() => page.GetLogicalDescendants().OfType<TextBox>().Single();
        Click("English Reflex");
        Answer().Text = "Private draft";
        Click("Compare");
        Assert.IsTrue(page.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text!.Contains("Private draft")));
        Click("Listen");
        Assert.AreEqual(EnglishReflex.Round(run.Today, 0)[0].Polite, audio.LastText);
        Click("Shadowing");
        var model = EnglishReflex.Round(run.Today, 0)[0];
        foreach (var phrase in model.Phrases)
        {
            Click("Slow 0.8×");
            Assert.AreEqual(phrase, audio.LastText);
            Assert.AreEqual(0.8, audio.Speed);
            Click(phrase == model.Phrases.Last() ? "Full sentence" : "Next phrase");
            Assert.IsNull(audio.LastText);
        }
        Click("Hide text");
        Assert.IsFalse(page.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text!.Contains(model.Polite)));
        Click("Listen");
        Assert.AreEqual(model.Polite, audio.LastText);
        Click("Show text");
        Assert.IsTrue(page.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text!.Contains(model.Polite)));
        Click("Restart phrases");
        Click("Back to comparison");
        Assert.IsTrue(page.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text!.Contains("Private draft")));
        Click("Try again");
        Assert.IsTrue(string.IsNullOrEmpty(Answer().Text));
        Assert.IsNull(audio.LastText);
        for (int i = 0; i < 3; i++) { Click("Compare"); Click("Next"); }
        Click("Another round");
        Click("Back to Daily Plan");
        Click("Resume");
        Assert.AreSame(before, run.Session);
        Assert.AreSame(before, store.Load());
    }
}
