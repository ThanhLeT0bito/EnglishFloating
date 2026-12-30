using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using PteFloatingSentence.Core;
using PteFloatingSentence.Mac.Infrastructure;
using PteFloatingSentence.Windows.Infrastructure;
using PteFloatingSentence.Windows.LiveTranscript;

namespace PteFloatingSentence.Mac.Tests;

/// <summary>Live Transcript, Conversation and Retell recognition with fake audio, speech engine, AI and Keychain.</summary>
public sealed partial class SentenceWindowRenderTests
{
    private sealed class FakeCapture : IAudioCapture
    {
        public LiveTranscriptOptions? Started;
        public bool Disposed;
        public Exception? Failure;
        public event Action<TranscriptSource, byte[]>? AudioAvailable;
        public event Action<TranscriptSource, Exception?>? CaptureStopped { add { } remove { } }
        public void Start(LiveTranscriptOptions options) { if (Failure != null) throw Failure; Started = options; }
        public void Send(TranscriptSource source, byte[] pcm) => AudioAvailable?.Invoke(source, pcm);
        public void Dispose() => Disposed = true;
    }

    private sealed class FakeEngine : ITranscriptionEngine
    {
        public TaskCompletionSource? Download;
        public byte[] Last = [];
        public string Name => "Fake";
        public event Action<TranscriptResult>? ResultReceived;
        public event Action<string>? StatusChanged;
        public event Action<Exception>? Faulted { add { } remove { } }
        public Task StartAsync(IReadOnlyList<TranscriptSource> sources, CancellationToken token)
        {
            if (Download == null) return Task.CompletedTask;
            StatusChanged?.Invoke("Downloading speech model…");
            return Download.Task;
        }
        public void PushAudio(TranscriptSource source, ReadOnlySpan<byte> pcm) => Last = pcm.ToArray();
        public string? LastWords;
        public Task StopAsync() { if (LastWords is { } words) Hear(TranscriptSource.Meeting, words); return Task.CompletedTask; }
        public ValueTask DisposeAsync() => new(StopAsync());
        public void Hear(TranscriptSource source, string text) => ResultReceived?.Invoke(new TranscriptResult(source, true,
            text.Split(' ').Select((w, i) => new TranscriptWord(w, i, i + 0.5)).ToList()));
    }

    private sealed class FakeAi : IJsonLlmClient
    {
        public string ProviderName => "Fake";
        public bool HasKey => true;
        public Task<string> GenerateJsonAsync(string system, string user, object schema, double? temperature = null, CancellationToken token = default) =>
            Task.FromResult("""
                {"reply":"What would you like?","betterWay":"I'd like a tea, please.","note":"Lịch sự hơn","english":"A tea, please.","vietnamese":"Cho tôi trà.",
                 "phrase":"lasting","ipa":"/ˈlɑːstɪŋ/","meaningEnglish":"for a long time","meaningVietnamese":"lâu dài","example":"A lasting change.",
                 "translations":["Bản dịch"],"summaryEnglish":"Short.","summaryVietnamese":"Ngắn.","actionItems":[],"decisions":[]}
                """);
    }

    private sealed class EmptyKeychain : IMacKeychainAccess
    {
        private byte[]? _value;
        public int Read(out byte[]? data) { data = _value?.ToArray(); return data == null ? -25300 : 0; }
        public int Write(byte[] data) { _value = data.ToArray(); return 0; }
        public int Delete() { _value = null; return 0; }
    }

    private sealed class MeetingHarness : IDisposable
    {
        private readonly string _directory = Directory.CreateTempSubdirectory("meeting-mac-").FullName;
        public FakeCapture Capture { get; } = new();
        public FakeEngine Engine { get; } = new();
        public MeetingServices Services { get; }
        public Window Window { get; } = new() { Width = 760, Height = 700 };
        public List<string> Spoken { get; } = [];

        public MeetingHarness(bool microphone = true) => Services = new MeetingServices
        {
            Recordings = new TranscriptRecordingStore(Path.Combine(_directory, "transcripts")),
            Conversations = new ConversationStore(Path.Combine(_directory, "conversations")),
            DeepgramKey = new MacKeychainApiKeyStore(new EmptyKeychain()),
            Assistant = new AiTranscriptAssistant(new FakeAi()),
            NewCapture = () => Capture, NewEngine = _ => Engine,
            Microphones = () => [new AudioDeviceInfo("usb", "USB mic")],
            MicrophoneAccess = _ => Task.FromResult(microphone),
            LocalVoice = (text, _) => { Spoken.Add(text); return Task.CompletedTask; }
        };

        public T Show<T>(T page) where T : Control
        {
            Window.Content = page;
            Window.Show();
            Dispatcher.UIThread.RunJobs();
            return page;
        }

        public void Dispose()
        {
            Window.Close();
            Directory.Delete(_directory, true);
        }
    }

    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void KeepLogOutOfRealAppData() =>
        LiveTranscriptFolder.Local = Path.Combine(Path.GetTempPath(), "englishfloating-mac-tests");

    /// <summary>Pumps the UI itself: no dispatcher loop runs in these tests, so awaiting would never return.</summary>
    private static void Until(Func<bool> done, string what)
    {
        for (var i = 0; i < 300; i++)
        {
            Dispatcher.UIThread.RunJobs();
            if (done()) return;
            Thread.Sleep(20);
        }
        Assert.Fail("Timed out: " + what);
    }

    private static bool Says(Control root, string text) => Visible<TextBlock>(root).Any(t => t.Text?.Contains(text) == true);
    private static Button Btn(Control root, string label) => Visible<Button>(root).First(b => Equals(b.Content, label));

    [TestMethod]
    public void Conversation_DictatesSendsCoachesAndSaves()
    {
        using var h = new MeetingHarness();
        var page = h.Show(new ConversationPage(h.Services));
        Press(page, "Start conversation");
        Until(() => Visible<Button>(page).Any(b => Equals(b.Content, "🎤 Talk") && b.IsEffectivelyEnabled), "opening");
        Assert.IsTrue(page.IsActive);
        Assert.IsTrue(h.Capture.Started is { IncludeMicrophone: true, IncludeSystemAudio: false });
        Assert.IsTrue(Says(page, "What would you like?"));
        CollectionAssert.Contains(h.Spoken, "What would you like?");

        // Nothing reaches the engine until Talk is pressed.
        h.Capture.Send(TranscriptSource.Microphone, [1, 2]);
        Assert.AreEqual(0, h.Engine.Last.Length);
        Press(page, "🎤 Talk");
        h.Capture.Send(TranscriptSource.Microphone, [1, 2]);
        Assert.AreEqual(2, h.Engine.Last.Length);
        h.Engine.Hear(TranscriptSource.Microphone, "I want tea");
        Until(() => Says(page, "I want tea"), "live text");
        Press(page, "■ Stop");
        var draft = Visible<TextBox>(page).Single(b => b.Name == "ConversationDraft");
        Until(() => draft.Text == "I want tea", "draft");
        Press(page, "Send");
        Until(() => Says(page, "Better: I'd like a tea, please."), "coaching");
        Assert.IsNotNull(h.Window.CaptureRenderedFrame());

        Press(page, "End");
        Until(() => h.Capture.Disposed, "microphone released");
        Assert.IsFalse(page.IsActive);
        var saved = h.Services.Conversations.List().Single();
        Assert.AreEqual(3, saved.Turns.Count);
        Assert.AreEqual("I'd like a tea, please.", saved.Turns[1].BetterWay);
        Press(page, "Delete");
        Press(page, "Confirm delete");
        Assert.AreEqual(0, h.Services.Conversations.List().Count);
    }

    [TestMethod]
    public void VoiceDraft_ReadsTheWholeRecordingAndFallsBackToLiveText() =>
        // Off the UI thread: nothing pumps it here, so awaiting on it would never return.
        Task.Run(CheckVoiceDraftAsync).GetAwaiter().GetResult();

    private static async Task CheckVoiceDraftAsync()
    {
        var capture = new FakeCapture();
        var engine = new FakeEngine();
        byte[] heard = [];
        Func<string> recognize = () => "I am testing this feature.";
        await using var session = new LiveTranscriptSession(capture, new LiveTranscriptOptions(IncludeMicrophone: true, IncludeSystemAudio: false),
            null, null, _ => engine, (pcm, _) => { heard = pcm; return Task.FromResult(recognize()); });
        session.SetPaused(true);
        await session.StartAsync();
        capture.Send(TranscriptSource.Microphone, [9, 9]); // before Talk

        session.StartUtterance();
        capture.Send(TranscriptSource.Microphone, [1, 2]);
        capture.Send(TranscriptSource.Microphone, [3, 4]);
        engine.Hear(TranscriptSource.Microphone, "this future on");
        Assert.AreEqual("I am testing this feature.", await session.FinishUtteranceAsync(default));
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 4 }, heard);

        recognize = () => throw new InvalidOperationException("model");
        session.StartUtterance();
        capture.Send(TranscriptSource.Microphone, [5, 6]);
        engine.Hear(TranscriptSource.Microphone, "live words");
        Assert.AreEqual("live words", await session.FinishUtteranceAsync(default));
        CollectionAssert.AreEqual(new byte[] { 5, 6 }, heard);

        recognize = () => "Thank you."; // invented for silence
        session.StartUtterance();
        capture.Send(TranscriptSource.Microphone, [0, 0]);
        Assert.AreEqual("", await session.FinishUtteranceAsync(default));
    }

    [TestMethod]
    public void Conversation_HidingDuringModelDownloadNeverOpensTheMicrophone()
    {
        using var h = new MeetingHarness();
        h.Engine.Download = new TaskCompletionSource();
        var page = h.Show(new ConversationPage(h.Services));
        Press(page, "Start conversation");
        Until(() => Says(page, "Downloading speech model"), "download status");
        _ = page.StopAsync();
        h.Engine.Download.SetResult();
        Until(() => Btn(page, "Start conversation").IsEffectivelyEnabled, "ready again");
        Thread.Sleep(100);
        Dispatcher.UIThread.RunJobs();
        Assert.IsNull(h.Capture.Started);
        Assert.IsFalse(page.IsActive);
        Assert.AreEqual(0, h.Services.Conversations.List().Count);
    }

    [TestMethod]
    public void Meeting_ExplainsMissingMicrophoneAccess()
    {
        using var h = new MeetingHarness(microphone: false);
        var page = h.Show(new ConversationPage(h.Services));
        Press(page, "Start conversation");
        Until(() => Says(page, RetellView.NoAccess), "access message");
        Assert.IsFalse(page.IsActive);
        Assert.IsTrue(Btn(page, "Start conversation").IsEffectivelyEnabled);

        h.Services.Recordings.SaveOptions(new LiveTranscriptOptions(IncludeMicrophone: true));
        var transcript = h.Show(new LiveTranscriptPage(new MacAppController(AppSettings.Default, _ => { }), h.Services));
        Press(transcript, "● Record");
        Until(() => Says(transcript, RetellView.NoAccess), "access message");
        Assert.IsNull(h.Capture.Started);
    }

    [TestMethod]
    public void LiveTranscript_RecordsTranslatesExplainsAndSaves()
    {
        using var h = new MeetingHarness();
        h.Services.Recordings.SaveOptions(new LiveTranscriptOptions(IncludeMicrophone: true, MicrophoneDeviceId: "usb", HideConversationText: true));
        var controller = new MacAppController(AppSettings.Default, _ => { });
        var page = h.Show(new LiveTranscriptPage(controller, h.Services));
        Press(page, "● Record");
        Until(() => h.Capture.Started != null && Btn(page, "Pause").IsEffectivelyEnabled, "recording");
        Assert.AreEqual("usb", h.Capture.Started!.MicrophoneDeviceId);

        // The microphone starts muted: silence keeps the channels aligned.
        h.Capture.Send(TranscriptSource.Microphone, [7, 7]);
        CollectionAssert.AreEqual(new byte[] { 0, 0 }, h.Engine.Last);
        Press(page, "🎤 Mic off");
        h.Capture.Send(TranscriptSource.Microphone, [7, 7]);
        CollectionAssert.AreEqual(new byte[] { 7, 7 }, h.Engine.Last);

        h.Engine.Hear(TranscriptSource.Meeting, "We need a lasting solution.");
        Until(() => Says(page, "We need a lasting solution."), "caption");
        Visible<CheckBox>(page).Single(c => Equals(c.Content, "Vietnamese subtitles")).IsChecked = true;
        Until(() => Says(page, "Bản dịch"), "translation");

        var caption = Visible<SelectableTextBlock>(page).Single(t => t.Text == "We need a lasting solution.");
        caption.SelectionStart = 10;
        caption.SelectionEnd = 17;
        caption.RaiseEvent(new Avalonia.Input.TappedEventArgs(Avalonia.Input.InputElement.DoubleTappedEvent, null!));
        Until(() => Visible<Button>(page).Any(b => Equals(b.Content, "+ Flashcard")), "explanation");
        Press(page, "+ Flashcard");
        var card = controller.Settings.CustomFlashcardDecks.Single(d => d.Name == "Meeting words").Cards.Single();
        Assert.AreEqual("lasting", card.Phrase);

        Visible<TextBox>(page).Single(b => b.Name == "RecordingName").Text = "Team call";
        Press(page, "Rename");
        Press(page, "■ Stop & save");
        Until(() => Says(page, "Saved “Team call”"), "saved");
        Assert.IsTrue(h.Capture.Disposed);
        Assert.AreEqual("Team call", h.Services.Recordings.List().Single().Name);
        Press(page, "Summarise");
        Until(() => h.Services.Recordings.List().Single().Summary?.Contains("Ngắn.") == true, "summary");
        Press(page, "A+");
        Assert.IsTrue(h.Services.Recordings.LoadOptions() is { FontSize: 18, HideConversationText: true });
        Assert.IsNotNull(h.Window.CaptureRenderedFrame());
        Press(page, "Delete");
        Press(page, "Confirm delete");
        Assert.AreEqual(0, h.Services.Recordings.List().Count);
    }

    [TestMethod]
    public void LiveTranscript_ShowsStartErrorAndCanRecordAgain()
    {
        using var h = new MeetingHarness();
        h.Capture.Failure = new InvalidOperationException("needs macOS 14.2");
        var page = h.Show(new LiveTranscriptPage(new MacAppController(AppSettings.Default, _ => { }), h.Services));
        Press(page, "● Record");
        Until(() => Says(page, "Could not start: needs macOS 14.2"), "error");
        Assert.IsFalse(page.IsRecording);
        h.Capture.Failure = null;
        Press(page, "● Record");
        Until(() => h.Capture.Started != null, "recording");
        h.Engine.Hear(TranscriptSource.Meeting, "Hello there everyone.");
        Until(() => Says(page, "Hello there everyone."), "caption");
        h.Engine.LastWords = "See you tomorrow.";
        page.StopForExit();
        Assert.IsTrue(h.Capture.Disposed);
        StringAssert.Contains(h.Services.Recordings.List().Single().Lines[^1].Text, "See you tomorrow.");
    }

    [TestMethod]
    public void Settings_ShowsMeetingPagesAndStopsRecordingWhenHidden()
    {
        using var h = new MeetingHarness();
        var controller = new MacAppController(AppSettings.Default, _ => { });
        var transcript = new LiveTranscriptPage(controller, h.Services);
        var window = new SettingsWindow(controller, new NoopPhraser(), new MacKeychainApiKeyStore(new EmptyKeychain()),
            new MacLoginItemRegistration(), _ => { }, () => { }, transcriptPage: transcript, conversationPage: new ConversationPage(h.Services));
        window.Show();
        try
        {
            window.SelectPage(SettingsPageId.Conversation);
            Assert.IsTrue(Says(window, "Practice a conversation"));
            Assert.IsNotNull(window.CaptureRenderedFrame());
            window.SelectPage(SettingsPageId.LiveTranscript);
            Press(transcript, "● Record");
            Until(() => h.Capture.Started != null, "recording");
            h.Engine.Hear(TranscriptSource.Meeting, "We need a lasting solution.");
            Until(() => Says(window, "We need a lasting solution."), "caption");
            Assert.IsNotNull(window.CaptureRenderedFrame());
            window.SelectPage(SettingsPageId.Conversation);
            Assert.IsTrue(transcript.IsRecording);
            window.Hide();
            Until(() => h.Services.Recordings.List().Count == 1, "saved on hide");
            Assert.IsTrue(h.Capture.Disposed);
        }
        finally { window.Close(); }
    }

    [TestMethod]
    public void Settings_AdaptsToTheWindowSize()
    {
        using var h = new MeetingHarness();
        var window = new SettingsWindow(new MacAppController(AppSettings.Default, _ => { }), new NoopPhraser(), new MacKeychainApiKeyStore(new EmptyKeychain()),
            new MacLoginItemRegistration(), _ => { }, () => { }, conversationPage: new ConversationPage(h.Services));
        window.Show();
        try
        {
            void Resize(double width)
            {
                window.Width = width;
                Dispatcher.UIThread.RunJobs();
                window.CaptureRenderedFrame();
            }
            bool Shows(string label) => Visible<Button>(window).Any(b => Equals(b.Content, label));
            window.SelectPage(SettingsPageId.Conversation);
            Resize(1400);
            Assert.IsTrue(Shows("Grammar"));
            Assert.IsFalse(Shows("☰ Menu"));
            Assert.IsFalse(Shows("History ↓")); // the history is beside the page
            Resize(window.MinWidth);
            Assert.IsFalse(Shows("Grammar"));
            Assert.IsTrue(Shows("History ↓"));
            foreach (var button in Visible<Button>(window))
                Assert.IsTrue(button.TranslatePoint(new(button.Bounds.Width, 0), window)!.Value.X <= window.MinWidth, $"{button.Content} is cut off");
            Press(window, "☰ Menu");
            Press(window, "Conversation");
            Assert.IsFalse(Shows("Grammar"));
            Resize(1020);
            Assert.IsTrue(Shows("Grammar"));
        }
        finally { window.Close(); }
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Retell_FillsTranscriptOrFallsBackToTyping(bool available)
    {
        var busy = true;
        var retell = new RetellView
        {
            NewRecorder = () => new FakeRecorder(Tone()), MicrophoneAccess = _ => Task.FromResult(true), MicBusy = () => busy,
            Speak = (_, started, _) => { started(); return Task.CompletedTask; },
            Recognize = async (_, _) => { await Task.Yield(); return available ? "I said this" : throw new FileNotFoundException(); }
        };
        using var h = new PteHarness(retell);
        Press(h.Page, "Retell Lecture");
        h.Choose(FirstPassage);
        Visible<ComboBox>(h.Page).First().SelectedIndex = 2;
        Press(h.Page, "Listen");
        Assert.IsTrue(h.Shows("End the active Live Transcript or Conversation first."));
        busy = false;
        Press(h.Page, "Listen");
        Press(h.Page, "Record answer");
        Press(h.Page, "Stop and save");
        Until(() => Btn(h.Page, "Save and compare").IsEffectivelyEnabled, "review");
        Assert.AreEqual(available ? "I said this" : "", h.Box("RetellTranscript").Text);
        Assert.AreEqual(available ? "I said this" : "", h.Store.Takes(FirstPassage).Single().Transcript);
        Assert.AreEqual(!available, h.Shows("Speech recognition is not available yet"));
    }
}
