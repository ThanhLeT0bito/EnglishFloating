using Avalonia.Controls;
using Avalonia.Threading;
using PteFloatingSentence.Core;
using PteFloatingSentence.Core.Pte;
using PteFloatingSentence.Mac.Infrastructure;
using PteFloatingSentence.Windows;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Mac.Tests;

public sealed partial class SentenceWindowRenderTests
{
    private sealed class ManualClock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 12, 30, 8, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
        public override long GetTimestamp() => Now.UtcTicks;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
    }

    private sealed class FakeRecorder(byte[] pcm) : IRetellRecorder
    {
        public bool Started, Disposed;
        public event Action? Interrupted;
        public void Start() => Started = true;
        public byte[] Stop() => pcm;
        public void Dispose() => Disposed = true;
        public void Unplug() => Interrupted?.Invoke();
    }

    private sealed class PteHarness : IDisposable
    {
        private readonly string _directory = Directory.CreateTempSubdirectory("pte-mac-").FullName;
        public ManualClock Clock { get; } = new();
        public PteStore Store { get; }
        public PteSkillsPage Page { get; }
        public Window Window { get; }

        public PteHarness(RetellView? retell = null)
        {
            Store = new PteStore(_directory);
            Page = new PteSkillsPage(Store, retell: retell, clock: Clock);
            Window = new Window { Content = Page, Width = 760, Height = 640 };
            Window.Show();
        }

        public void Choose(Passage p) => Visible<Button>(Page).Single(b => Equals(b.Tag, p.Id))
            .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        public TextBox Box(string name) => Visible<TextBox>(Page).Single(b => b.Name == name);
        public bool Shows(string text) => Visible<TextBlock>(Page).Any(t => t.Text?.Contains(text) == true);

        public void Dispose()
        {
            Window.Close();
            Directory.Delete(_directory, true);
        }
    }

    private static readonly Passage FirstPassage = PteLibrary.Filter(Catalog.Seeds, null, null)[0];

    [TestMethod]
    public void PteLibrary_FiltersAndSavesNotes()
    {
        using var h = new PteHarness();
        Assert.AreEqual(Catalog.Seeds.Count, Visible<Button>(h.Page).Count(b => b.Tag is string));
        var level = Visible<ComboBox>(h.Page).Single(c => c.Items.Contains("All levels"));
        level.SelectedItem = "C1";
        Assert.AreEqual(Catalog.Seeds.Count(p => p.Level == "C1"), Visible<Button>(h.Page).Count(b => b.Tag is string));
        Press(h.Page, "Clear filters");
        h.Choose(FirstPassage);
        Visible<TextBox>(h.Page).Single().Text = "my idea";
        h.Page.Suspend();
        Assert.AreEqual("my idea", h.Store.Attempts().Single().Notes);
        h.Page.Resume();
        Press(h.Page, "Back to library");
        Assert.IsTrue(h.Shows($"1 of {Catalog.Seeds.Count} seen"));
    }

    [TestMethod]
    public void Foundation_ChecksEachStepAndKeepsDraftWhenLeaving()
    {
        using var h = new PteHarness();
        h.Choose(FirstPassage);
        Press(h.Page, "Foundation Skills");
        Press(h.Page, "Check");
        Assert.IsTrue(h.Shows("Add your response first"));
        foreach (var (box, s) in Visible<ComboBox>(h.Page).ToArray().Zip(FirstPassage.Sentences)) box.SelectedItem = s.Role.ToString();
        Press(h.Page, "Check");
        Assert.IsTrue(h.Shows($"Labels matched: {FirstPassage.Sentences.Length}/{FirstPassage.Sentences.Length}"));
        Press(h.Page, "Next");
        h.Box("FoundationAnswer").Text = "unfinished keywords";
        h.Page.Suspend();
        var saved = h.Store.Attempts();
        Assert.IsNotNull(saved.Single(a => a.Mode == "main").SubmittedUtc);
        Assert.AreEqual("unfinished keywords", saved.Single(a => a.Mode == "keywords").Answer);
        Press(h.Page, "Skip for now");
        Assert.AreEqual("", h.Box("FoundationAnswer").Text ?? "");
    }

    [TestMethod]
    public void Swt_GuidedSubmitShowsSampleAndRetryComparesAnswers()
    {
        using var h = new PteHarness();
        Press(h.Page, "Practice SWT");
        h.Choose(FirstPassage);
        Press(h.Page, "Start Guided");
        h.Box("SwtAnswer").Text = "Too short.";
        Assert.IsTrue(h.Shows("Use 5–75 words."));
        h.Box("SwtAnswer").Text = "This passage explains one clear idea about learning.";
        Assert.IsTrue(h.Shows("Form matches the local checks."));
        Press(h.Page, "Submit");
        Assert.IsTrue(h.Box("SwtAnswer").IsReadOnly);
        Assert.IsTrue(h.Shows("Sample summary"));
        h.Clock.Now += TimeSpan.FromMinutes(1);
        Press(h.Page, "Retry");
        h.Box("SwtAnswer").Text = "This is a second and better summary sentence.";
        Press(h.Page, "Submit");
        Assert.IsTrue(h.Shows("Previous\nThis passage explains"));
        Assert.AreEqual(2, h.Store.Attempts().Count(a => a.SubmittedUtc != null));
    }

    [TestMethod]
    public void Swt_TimedDraftIsSubmittedWhenTimeRunsOutWhileAway()
    {
        using var h = new PteHarness();
        Press(h.Page, "Practice SWT");
        h.Choose(FirstPassage);
        Press(h.Page, "Start Timed");
        Assert.IsTrue(h.Shows("10:00"));
        h.Box("SwtAnswer").Text = "My last draft before leaving.";
        h.Page.Suspend();
        h.Clock.Now += TimeSpan.FromMinutes(11);
        h.Page.Resume();
        var attempt = h.Store.Attempts().Single();
        Assert.IsTrue(attempt.TimedOut);
        Assert.AreEqual("My last draft before leaving.", attempt.Answer);
        Assert.IsTrue(h.Shows("Time expired."));
    }

    private static byte[] Tone()
    {
        var pcm = new byte[32000];
        for (var i = 0; i < pcm.Length; i += 2) pcm[i + 1] = (byte)(i / 2 % 40 < 20 ? 0x10 : 0xF0);
        return pcm;
    }

    [TestMethod]
    public void Retell_TimedOpensMicrophoneAfterPreparationAndSavesTake()
    {
        var clock = new ManualClock();
        var recorder = new FakeRecorder(Tone());
        var cues = 0;
        var retell = new RetellView
        {
            Clock = clock, NewRecorder = () => recorder, Cue = () => cues++,
            MicrophoneAccess = _ => Task.FromResult(true), Speak = (_, started, _) => { started(); return Task.CompletedTask; }
        };
        using var h = new PteHarness(retell);
        Press(h.Page, "Retell Lecture");
        h.Choose(FirstPassage);
        Visible<ComboBox>(h.Page).First().SelectedIndex = 4;
        Press(h.Page, "Start timed retell");
        Assert.IsTrue(h.Shows("Prepare"));
        clock.Now += TimeSpan.FromSeconds(9.6);
        retell.Tick();
        Assert.AreEqual(1, cues);
        Assert.IsFalse(recorder.Started);
        clock.Now += TimeSpan.FromSeconds(0.5);
        retell.Tick();
        Assert.IsTrue(recorder.Started);
        clock.Now += TimeSpan.FromSeconds(40);
        retell.Tick();
        Assert.IsTrue(recorder.Disposed);
        h.Box("RetellTranscript").Text = FirstPassage.Ideas[0].Aliases[0];
        Press(h.Page, "Save and compare");
        var take = h.Store.Takes(FirstPassage).Single();
        Assert.AreEqual(FirstPassage.Ideas[0].Aliases[0], take.Transcript);
        Assert.IsTrue(File.Exists(h.Store.AudioPath(take.Id)));
        Assert.IsTrue(h.Shows($"Keyword matches 1/{FirstPassage.Ideas.Length}"));
        Press(h.Page, "Delete recording");
        Press(h.Page, "Confirm delete");
        Assert.IsFalse(File.Exists(h.Store.AudioPath(take.Id)));
    }

    [TestMethod]
    public void Retell_StopsBeforeListeningWithoutMicrophoneAccessAndDiscardsRecordingOnLeave()
    {
        var allowed = false;
        var spoken = 0;
        var recorder = new FakeRecorder(Tone());
        var retell = new RetellView
        {
            NewRecorder = () => recorder, MicrophoneAccess = _ => Task.FromResult(allowed),
            Speak = (_, started, _) => { spoken++; started(); return Task.CompletedTask; }
        };
        using var h = new PteHarness(retell);
        Press(h.Page, "Retell Lecture");
        h.Choose(FirstPassage);
        Visible<ComboBox>(h.Page).First().SelectedIndex = 2;
        Press(h.Page, "Listen");
        Assert.AreEqual(0, spoken);
        Assert.IsTrue(h.Shows(RetellView.NoAccess));
        allowed = true;
        Press(h.Page, "Listen");
        Press(h.Page, "Record answer");
        h.Page.Suspend();
        Assert.IsTrue(recorder.Disposed);
        Assert.AreEqual(0, h.Store.Takes(FirstPassage).Length);
    }

    [TestMethod]
    public void Retell_ExpandsWholeShortcutsOnly()
    {
        Assert.AreEqual("temp up temperature", RetellView.Expand("temp up", "temp = temperature\nte = wrong\nbad line"));
        Assert.AreEqual("template", RetellView.Expand("template", "temp = temperature"));
    }

    [TestMethod]
    public void AiPage_HybridRouteChangeBecomesCustomAndPersists()
    {
        AppSettings? saved = null;
        var controller = new MacAppController(AppSettings.Default, s => saved = s);
        var stores = new Dictionary<AiProvider, MacKeychainApiKeyStore>();
        var page = new AiSettingsPage(controller, stores) { CliInstalled = _ => false };
        var window = new Window { Content = new ScrollViewer { Content = page }, Width = 760, Height = 900 };
        window.Show();
        try
        {
            Visible<RadioButton>(page).Single(r => r.Name == "HybridMode").IsChecked = true;
            Assert.IsTrue(saved!.AiRouting.Hybrid);
            Assert.IsTrue(Visible<TextBlock>(page).Any(t => t.Text?.Contains("Install Kiro CLI") == true));
            Visible<ComboBox>(page).Single(c => c.Name == "RoutingPreset").SelectedIndex = (int)AiPreset.Economy;
            Assert.AreEqual(AiPreset.Economy, saved.AiRouting.Preset);
            Visible<ComboBox>(page).Single(c => c.Name == "GrammarLessonProvider").SelectedIndex = (int)AiProvider.Gemini;
            Assert.AreEqual(AiPreset.Custom, saved.AiRouting.Preset);
            Assert.AreEqual(new AiRoute(AiProvider.Gemini, AiRouting.Models(AiProvider.Gemini)[0]), saved.AiRouting.Route(AiFeature.GrammarLesson));
            Assert.AreEqual(AiProvider.Groq, saved.AiRouting.Route(AiFeature.WritingCheck).Provider);
            Visible<RadioButton>(page).Single(r => r.Name == "SingleMode").IsChecked = true;
            Assert.IsFalse(saved.AiRouting.Hybrid);
            Visible<RadioButton>(page).Single(r => Equals(r.Content, "Claude Code CLI")).IsChecked = true;
            Assert.IsTrue(Visible<TextBlock>(page).Any(t => t.Text?.Contains("Cannot find Claude Code") == true));
        }
        finally { window.Close(); }
    }

    [TestMethod]
    public void Roadmap_StageSixOpensSwt()
    {
        var controller = new MacAppController(AppSettings.Default, _ => { });
        var page = new RoadmapSettingsPage(controller);
        var opened = 0;
        page.SwtRequested += () => opened++;
        var window = new Window { Content = page, Width = 760, Height = 640 };
        window.Show();
        try { Press(page, "Practice SWT"); Assert.AreEqual(1, opened); }
        finally { window.Close(); }
    }
}

[TestClass]
public sealed class MacCliTests
{
    private string _directory = "";
    [TestInitialize] public void Create() => _directory = Directory.CreateTempSubdirectory("cli-mac-").FullName;
    [TestCleanup] public void Delete() => Directory.Delete(_directory, true);

    [TestMethod]
    public void FindSkipsFilesThatAreNotExecutable()
    {
        if (OperatingSystem.IsWindows()) return;
        var path = Path.Combine(_directory, "claude");
        File.WriteAllText(path, "#!/bin/sh\n");
        Assert.IsNull(CliExecutable.Find("claude", [_directory]));
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        Assert.AreEqual(path, CliExecutable.Find("claude", [_directory]));
    }

    [TestMethod]
    public async Task ProcessSendsPromptAndRemovesItsFolder()
    {
        if (OperatingSystem.IsWindows()) return;
        string folder;
        using (var process = new CliProcess(AiProvider.ClaudeCli, "/bin/cat"))
        {
            folder = process.DirectoryPath;
            Assert.AreEqual("xin chào", await process.RunOnceAsync("xin chào", CancellationToken.None));
        }
        Assert.IsFalse(Directory.Exists(folder));
    }

    [TestMethod]
    public async Task CacheReusesAnswerPrivatelyAndSkipsInvalidOnes()
    {
        var cache = new CliResponseCache(_directory);
        var calls = 0;
        Task<string> Generate() { calls++; return Task.FromResult("{\"a\":1}"); }
        await cache.GetAsync("key", Generate, x => x, CancellationToken.None);
        Assert.AreEqual("{\"a\":1}", await cache.GetAsync("key", Generate, x => x, CancellationToken.None));
        Assert.AreEqual(1, calls);
        var file = Directory.GetFiles(_directory).Single();
        if (!OperatingSystem.IsWindows())
            Assert.AreEqual(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(file));
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() =>
            cache.GetAsync<string>("bad", Generate, _ => throw new InvalidOperationException(), CancellationToken.None));
        Assert.AreEqual(1, Directory.GetFiles(_directory).Length);
    }
}
