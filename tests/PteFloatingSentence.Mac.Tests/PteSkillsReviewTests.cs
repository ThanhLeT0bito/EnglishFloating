using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PteFloatingSentence.Core;
using PteFloatingSentence.Core.Pte;
using PteFloatingSentence.Mac.Infrastructure;
using PteFloatingSentence.Windows;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Mac.Tests;

public sealed partial class SentenceWindowRenderTests
{
    private static RetellView SpeakingView(Func<IRetellRecorder> recorder) => new()
    {
        NewRecorder = recorder, MicrophoneAccess = _ => Task.FromResult(true), Cue = () => { },
        Speak = (_, started, _) => { started(); return Task.CompletedTask; }
    };

    private static void RecordTake(PteHarness h)
    {
        Press(h.Page, "Listen");
        Press(h.Page, "Record answer");
        Press(h.Page, "Stop and save");
    }

    [TestMethod]
    public void Retell_ReportsMicrophoneFailureAsMicrophoneProblem()
    {
        var retell = new RetellView { MicrophoneAccess = _ => throw new InvalidOperationException("Core Audio") };
        using var h = new PteHarness(retell);
        Press(h.Page, "Retell Lecture");
        h.Choose(FirstPassage);
        Visible<ComboBox>(h.Page).First().SelectedIndex = 3;
        Press(h.Page, "Listen");
        Assert.IsTrue(h.Shows("Microphone unavailable."));
        Assert.IsFalse(h.Shows("internet"));
    }

    [TestMethod]
    [DataRow("leave")]
    [DataRow("again")]
    [DataRow("hide")]
    [DataRow("level")]
    [DataRow("view")]
    public void Retell_KeepsTypedTranscriptWithoutPressingCompare(string exit)
    {
        using var h = new PteHarness(SpeakingView(() => new FakeRecorder(Tone())));
        Press(h.Page, "Retell Lecture");
        h.Choose(FirstPassage);
        Visible<ComboBox>(h.Page).First().SelectedIndex = 3;
        RecordTake(h);
        h.Box("RetellTranscript").Text = "what I said";
        if (exit == "leave") Press(h.Page, "Back to lectures");
        else if (exit == "again") Press(h.Page, "Try again");
        else if (exit == "level") Visible<ComboBox>(h.Page).First().SelectedIndex = 0;
        else if (exit == "view")
        {
            Press(h.Page, "View answer");
            Assert.AreEqual("what I said", h.Box("RetellTranscript").Text);
        }
        else h.Page.Suspend();
        Assert.AreEqual("what I said", h.Store.Takes(FirstPassage).Single().Transcript);
    }

    [TestMethod]
    public void Retell_UnpluggedMicrophoneSavesPartialAnswer()
    {
        var recorder = new FakeRecorder(Tone());
        using var h = new PteHarness(SpeakingView(() => recorder));
        Press(h.Page, "Retell Lecture");
        h.Choose(FirstPassage);
        Visible<ComboBox>(h.Page).First().SelectedIndex = 3;
        Press(h.Page, "Listen");
        Press(h.Page, "Record answer");
        recorder.Unplug();
        Assert.IsTrue(h.Shows("Partial answer saved."));
        Assert.AreEqual(1, h.Store.Takes(FirstPassage).Length);
    }

    [TestMethod]
    public void Foundation_CombineOrderAndConnectionSurviveReopening()
    {
        using var h = new PteHarness();
        h.Choose(FirstPassage);
        Press(h.Page, "Foundation Skills");
        Press(h.Page, "5  Combine");
        var before = new FoundationSession(FirstPassage).IdeaOrder();
        Press(h.Page, "Move down");
        Press(h.Page, "Move down");
        Visible<ComboBox>(h.Page).Single().SelectedIndex = 3;
        Press(h.Page, "Save and exit");
        var saved = h.Store.Attempts().Single(a => a.Mode == "combine");
        CollectionAssert.AreEqual(before.Skip(1).Take(2).Append(before[0]).Concat(before.Skip(3)).ToArray(), saved.SelectedIds);
        Press(h.Page, "Foundation Skills");
        Assert.AreEqual(3, Visible<ComboBox>(h.Page).Single().SelectedIndex);
    }

    [TestMethod]
    public void AiPage_SavesCliModelWhenWindowHidesWhileTyping()
    {
        var controller = new MacAppController(AppSettings.Default with { AiProvider = AiProvider.ClaudeCli }, _ => { });
        var window = new SettingsWindow(controller, new NoopPhraser(), new MacKeychainApiKeyStore(), new MacLoginItemRegistration(), _ => { }, () => { });
        window.SelectPage(SettingsPageId.Ai);
        window.Show();
        try
        {
            var page = window.GetVisualDescendants().OfType<AiSettingsPage>().Single();
            page.CliInstalled = _ => true;
            page.RefreshProviders();
            Dispatcher.UIThread.RunJobs();
            var box = Visible<TextBox>(window).Single(b => b.Name == "ClaudeCliModel");
            box.Focus();
            box.Text = "sonnet";
            window.Close();
            Dispatcher.UIThread.RunJobs();
            Assert.AreEqual("sonnet", controller.Settings.ClaudeCliModel);
        }
        finally { window.AllowClose(); window.Close(); }
    }

    private sealed class PendingClient : IJsonLlmClient
    {
        public TaskCompletionSource<string> Answer = new();
        public CancellationToken Token;
        public string System = "";
        public string ProviderName => "Fake";
        public bool HasKey => true;
        public Task<string> GenerateJsonAsync(string system, string input, object schema, double? temperature = null, CancellationToken token = default)
        {
            Token = token;
            System = system;
            return Answer.Task;
        }
    }

    [TestMethod]
    public void AiPassage_LateAnswerAfterDiscardIsIgnoredAndGeneratorWorksAgain()
    {
        var client = new PendingClient();
        var directory = Directory.CreateTempSubdirectory("pte-ai-").FullName;
        var page = new PteSkillsPage(new PteStore(directory), new AiPteAuthor(client));
        var window = new Window { Content = page, Width = 760, Height = 640 };
        window.Show();
        try
        {
            Press(page, "+ AI passage");
            Press(page, "Generate");
            Press(page, "Discard");
            Assert.IsTrue(client.Token.IsCancellationRequested);
            client.Answer.SetResult("{}");
            Dispatcher.UIThread.RunJobs();
            Assert.IsFalse(Visible<TextBlock>(page).Any(t => t.Text?.Contains("Could not generate") == true));
            Press(page, "+ AI passage");
            client.Answer = new();
            Press(page, "Generate");
            client.Answer.SetResult("{}");
            Dispatcher.UIThread.RunJobs();
            Assert.IsTrue(Visible<TextBlock>(page).Any(t => t.Text?.Contains("Could not generate") == true));
            Assert.IsTrue(Visible<Button>(page).Single(b => Equals(b.Content, "Generate")).IsEnabled);
        }
        finally { window.Close(); Directory.Delete(directory, true); }
    }

    [TestMethod]
    public void Swt_AiReviewNeedsConsentAndIsSaved()
    {
        var client = new PendingClient();
        var directory = Directory.CreateTempSubdirectory("pte-ai-").FullName;
        var store = new PteStore(directory);
        var page = new PteSkillsPage(store, reviewer: new AiSwtReviewer(client));
        page.NativeLanguage = () => "ko";
        var window = new Window { Content = page, Width = 760, Height = 640 };
        window.Show();
        try
        {
            Press(page, "Practice SWT");
            Visible<Button>(page).Single(b => Equals(b.Tag, FirstPassage.Id)).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Press(page, "Start Guided");
            Visible<TextBox>(page).Single().Text = "This passage explains one clear idea about learning.";
            Press(page, "Submit");
            Assert.IsFalse(Visible<Button>(page).Single(b => Equals(b.Content, "AI Review")).IsEnabled);
            Visible<CheckBox>(page).Single().IsChecked = true;
            Press(page, "AI Review");
            StringAssert.Contains(client.System, "explanation in Korean");
            client.Answer.SetResult(System.Text.Json.JsonSerializer.Serialize(new
            {
                ideas = FirstPassage.Ideas.Select(i => new { ideaId = i.Id, status = "missing", evidence = "", hintVi = "Thiếu ý này." }),
                grammar = Array.Empty<string>(), vocabulary = Array.Empty<string>(), rewrite = "Peer tutoring helps students explain and learn together."
            }));
            Dispatcher.UIThread.RunJobs();
            Assert.IsTrue(Visible<TextBlock>(page).Any(t => t.Text?.Contains("Suggested rewrite\nPeer tutoring") == true));
            Assert.IsNotNull(store.ReadReview(store.Attempts().Single().Id));
        }
        finally { window.Close(); Directory.Delete(directory, true); }
    }
}
