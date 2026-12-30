using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using PteFloatingSentence.Core;
using PteFloatingSentence.Mac.Infrastructure;
using PteFloatingSentence.Windows;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Mac.Tests;

public sealed partial class SentenceWindowRenderTests
{
    private sealed class TestShadowMic : IRetellRecorder
    {
        public event Action? Interrupted { add { } remove { } }
        public bool Running;
        public void Start() => Running = true;
        public void Dispose() => Running = false;
        public byte[] Stop() => Enumerable.Repeat((byte)32, 24000).ToArray();
    }

    [TestMethod]
    public void ShadowingVoiceRequiresConsentAndKeepsTakeOnlyForCurrentTarget()
    {
        var mic = new TestShadowMic();
        string? sent = null, saved = null;
        var voice = new ShadowingVoice(() => mic, () => throw new InvalidOperationException(), _ => Task.FromResult(true),
            new SpeechProfileStore(() => saved, value => saved = value, () => saved = null),
            (_, _, text, _, _) =>
            {
                sent = text;
                return Task.FromResult(new PronunciationReport(91, 90, 88, 100, [new("spoken", 80, "None"), new(text.Split(' ')[0], 50, "Mispronunciation")]));
            }, action => action());
        var run = new DailySessionController(new(), () => new(), _ => Task.CompletedTask, WritingHistoryBook.InMemory());
        using var audio = new ReflexAudio();
        var page = new DailyPlanPage(run, audio, null, voice);
        void Click(string label) => page.GetLogicalDescendants().OfType<Button>().Single(b => Equals(b.Content, label))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        bool Has(string label) => page.GetLogicalDescendants().OfType<Button>().Any(b => Equals(b.Content, label));
        bool Shows(string text) => page.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text?.Contains(text) == true);
        page.Open();
        Click("English Reflex");
        Click("Compare");
        Click("Shadowing");
        Assert.IsFalse(mic.Running);
        Click("Listen");
        Click("Record");
        Assert.IsNull(audio.LastText);
        Assert.IsTrue(mic.Running);
        Assert.IsFalse(Has("Listen"));
        Click("Stop");
        Assert.IsFalse(mic.Running);
        Click("Score pronunciation");
        var fields = page.GetLogicalDescendants().OfType<TextBox>().ToArray();
        fields.Single(t => t.PasswordChar == '•').Text = "fake-key";
        fields.Single(t => t.PasswordChar != '•').Text = "demo-speech";
        Click("Save");
        Click("Score pronunciation");
        Assert.IsNull(sent);
        Click("Send to Azure");
        Assert.AreEqual(EnglishReflex.Round(run.Today, 0)[0].Phrases[0], sent);
        Assert.IsTrue(Shows("91") && Shows("spoken"));
        var word = sent!.Split(' ')[0].ToLowerInvariant();
        Click("Score history");
        Assert.IsTrue(Shows("91") && Shows(sent));
        Click("Back to Shadowing");
        Assert.IsTrue(Has("Play mine"));
        Click("Score history");
        Click("Weak words");
        Click("Practice " + word);
        Assert.IsFalse(Has("Play mine"));
        Click("Listen");
        Assert.AreEqual(word, audio.LastText);
        Click("Record");
        Click("Stop");
        Click("Score pronunciation");
        Click("Send to Azure");
        Assert.AreEqual(word, sent);
        Click("Weak words");
        Assert.IsTrue(Shows("2 takes"));
        Click("Score history");
        Click("Clear history");
        Click("Cancel");
        Assert.IsTrue(Shows("91"));
        Click("Clear history");
        Click("Confirm clear");
        Assert.IsTrue(Shows("No scores"));
        Click("Back to Shadowing");
        Click("Next phrase");
        Assert.IsFalse(Has("Play mine") || Shows("91"));
        Click("Next phrase");
        Click("Full sentence");
        Click("Hide text");
        Click("Record");
        Click("Stop");
        Click("Score pronunciation");
        Click("Send to Azure");
        Assert.AreEqual(EnglishReflex.Round(run.Today, 0)[0].Polite, sent);
        Assert.IsFalse(Shows("spoken") || Has("Score history"));
        Click("Show text");
        Assert.IsTrue(Shows("spoken"));
        Click("Record again");
        page.Leave();
        Assert.IsFalse(mic.Running);
        Assert.IsNull(page.Content);
    }
}
