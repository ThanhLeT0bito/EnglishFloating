using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows.Tests;

/// <summary>What the meeting pages do when the learner's language changes while they are open.</summary>
[TestClass, DoNotParallelize] // WPF cannot load XAML on several threads at once
public sealed class NativeLanguagePageTests
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    /// <summary>Answers only when the test says so, to reproduce late results.</summary>
    private sealed class GatedClient : IJsonLlmClient
    {
        public List<(string Instruction, string Data, TaskCompletionSource<string> Answer)> Requests { get; } = [];
        public bool HasKey => true;
        public string ProviderName => "Test";
        public Task<string> GenerateJsonAsync(string systemInstruction, string userText, object responseSchema,
            double? temperature = null, CancellationToken cancellationToken = default)
        {
            var answer = new TaskCompletionSource<string>();
            Requests.Add((systemInstruction, userText, answer));
            return answer.Task;
        }
    }

    [TestMethod]
    public void Subtitles_AreTranslatedAgainInTheNewLanguageAndLateOnesAreDropped() => RunOnSta(() =>
    {
        var page = new LiveTranscriptPage();
        var client = new GatedClient();
        var code = "vi";
        page.Assistant = new AiTranscriptAssistant(client);
        page.NativeLanguage = () => code;
        var box = (CheckBox)page.FindName("VietnameseCheck");
        var lines = (ItemsControl)page.FindName("LinesList");
        string? Shown() => (string?)lines.Items[0]!.GetType().GetProperty("Translation")!.GetValue(lines.Items[0]);
        void Answer(int request, string text)
        {
            Complete(client.Requests[request].Answer, $$"""{"translations":["{{text}}"]}""");
        }
        try
        {
            typeof(LiveTranscriptPage).GetMethod("ShowLines", Hidden)!.Invoke(page,
                [new[] { new TranscriptLine(TranscriptSource.Microphone, 0, "Hello.", 0, 1, true) }]);
            box.IsChecked = true;
            Assert.AreEqual(1, client.Requests.Count);

            code = "ko";
            page.RefreshNativeLanguage();
            Assert.AreEqual("Korean subtitles", box.Content);
            Assert.AreEqual(1, client.Requests.Count, "A second loop must not start.");

            Answer(0, "Xin chào.");
            Assert.IsNull(Shown(), "A late Vietnamese subtitle must not be shown.");
            Assert.AreEqual(2, client.Requests.Count);
            StringAssert.Contains(client.Requests[1].Data, "Korean");

            Answer(1, "안녕하세요.");
            Assert.AreEqual("안녕하세요.", Shown());
            page.RefreshNativeLanguage();
            Assert.AreEqual(2, client.Requests.Count, "A finished line must not be requested again.");

            box.IsChecked = false;
            code = "ja";
            page.RefreshNativeLanguage();
            Assert.IsNull(Shown());
            Assert.AreEqual(2, client.Requests.Count, "Nothing is translated while subtitles are off.");
        }
        finally
        {
            page.ShutdownAsync().GetAwaiter().GetResult();
        }
    });

    [TestMethod]
    public void Hint_FromTheOldLanguageIsDroppedAndTheConversationIsKept() => RunOnSta(() =>
    {
        var page = new ConversationPage();
        var client = new GatedClient();
        var code = "vi";
        page.Assistant = new AiTranscriptAssistant(client);
        page.NativeLanguage = () => code;
        var record = new ConversationRecord(Guid.NewGuid(), "Test", "Cafe", "A1", DateTimeOffset.Now,
            [new(ConversationRole.Assistant, "Milk?")]);
        Set(page, "_session", new LiveTranscript.LiveTranscriptSession(LiveTranscriptOptions.Default, null, null));
        Set(page, "_cts", new CancellationTokenSource());
        Set(page, "_record", record);
        var panel = (Border)page.FindName("HintPanel");
        var button = (Button)page.FindName("HintButton");
        var english = (TextBlock)page.FindName("HintEnglish");
        var topics = (ComboBox)page.FindName("TopicCombo");
        void Click() => button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        try
        {
            typeof(ConversationPage).GetMethod("SetTalkControlsEnabled", Hidden)!.Invoke(page, [true]);
            Assert.IsTrue(ToolTipService.GetIsEnabled(topics));
            Click();

            code = "ko";
            page.RefreshNativeLanguage();
            Assert.AreEqual(Visibility.Collapsed, panel.Visibility);
            Assert.IsTrue(button.IsEnabled);
            Assert.AreEqual(false, topics.Tag);
            Assert.IsFalse(ToolTipService.GetIsEnabled(topics));
            Complete(client.Requests[0].Answer, """{"english":"No.","vietnamese":"Không."}""");
            Assert.AreEqual("", english.Text);
            Assert.AreEqual(Visibility.Collapsed, panel.Visibility);

            Click();
            Complete(client.Requests[1].Answer, """{"english":"No.","korean":"아니요."}""");
            Assert.AreEqual("아니요.", ((TextBlock)page.FindName("HintVietnamese")).Text);

            // Reopening a cached hint after a change nobody announced asks again.
            Click();
            code = "ja";
            Click();
            Assert.AreEqual(3, client.Requests.Count);
            Assert.AreEqual(Visibility.Visible, panel.Visibility);

            // A result that arrives after an unannounced change is not shown either.
            code = "th";
            Complete(client.Requests[2].Answer, """{"english":"No.","japanese":"いいえ。"}""");
            Assert.AreEqual("", english.Text);
            Assert.AreEqual(Visibility.Collapsed, panel.Visibility);
            Assert.IsTrue(button.IsEnabled);
            Assert.AreSame(record, Get(page, "_record"));
        }
        finally
        {
            Set(page, "_record", null);
            page.ShutdownAsync().GetAwaiter().GetResult();
        }
    });

    [TestMethod]
    public void ReplyTip_FromTheOldLanguageIsDroppedAndTheTurnsAreKept() => RunOnSta(() =>
    {
        var directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var page = new ConversationPage();
        var client = new GatedClient();
        var code = "vi";
        page.Assistant = new AiTranscriptAssistant(client);
        page.NativeLanguage = () => code;
        Set(page, "_store", new LiveTranscript.ConversationStore(directory));
        Set(page, "_session", new LiveTranscript.LiveTranscriptSession(LiveTranscriptOptions.Default, null, null));
        Set(page, "_cts", new CancellationTokenSource());
        Set(page, "_record", new ConversationRecord(Guid.NewGuid(), "Test", "Cafe", "A1", DateTimeOffset.Now,
            [new(ConversationRole.Assistant, "Milk?")]));
        Set(page, "_talking", true); // keeps the reply from being read aloud
        try
        {
            var send = (Task)typeof(ConversationPage).GetMethod("SendAsync", Hidden)!.Invoke(page, ["No milk"])!;
            code = "ko";
            page.RefreshNativeLanguage();
            Complete(client.Requests[0].Answer, """{"reply":"Sure.","betterWay":"No milk, please.","note":"Thêm please."}""");

            Assert.IsTrue(send.IsCompletedSuccessfully);
            var turns = ((ConversationRecord)Get(page, "_record")!).Turns;
            Assert.AreEqual(3, turns.Count);
            Assert.AreEqual("No milk, please.", turns[1].BetterWay);
            Assert.AreEqual("", turns[1].Note);
            Assert.AreEqual("Sure.", turns[2].Text);
        }
        finally
        {
            Set(page, "_record", null);
            page.ShutdownAsync().GetAwaiter().GetResult();
            if (System.IO.Directory.Exists(directory)) System.IO.Directory.Delete(directory, true);
        }
    });

    [TestMethod]
    public void Subtitles_AreNotRequestedWhenTheLanguageIsUnchanged() => RunOnSta(() =>
    {
        var page = new LiveTranscriptPage();
        var client = new GatedClient();
        var code = "vi";
        page.Assistant = new AiTranscriptAssistant(client);
        page.NativeLanguage = () => code;
        try
        {
            ((CheckBox)page.FindName("VietnameseCheck")).IsChecked = true;
            OpenSavedRecording(page, 13);
            page.RefreshNativeLanguage();
            Assert.AreEqual(0, client.Requests.Count, "Saving settings must not translate the open recording.");

            code = "ko";
            page.RefreshNativeLanguage();
            Assert.AreEqual(1, client.Requests.Count);
            StringAssert.Contains(client.Requests[0].Data, "Korean");
        }
        finally
        {
            page.ShutdownAsync().GetAwaiter().GetResult();
        }
    });

    [TestMethod]
    public void Subtitles_RefreshDuringTheWaitDoesNotAddAFollowUp() => RunOnSta(() =>
    {
        var page = new LiveTranscriptPage();
        var client = new GatedClient();
        var code = "vi";
        page.Assistant = new AiTranscriptAssistant(client);
        page.NativeLanguage = () => code;
        try
        {
            OpenSavedRecording(page, 13); // one more than a batch
            ((CheckBox)page.FindName("VietnameseCheck")).IsChecked = true;
            Complete(client.Requests[0].Answer, """{"translations":[]}""");

            page.RefreshNativeLanguage();
            Assert.AreEqual(1, client.Requests.Count, "The follow-up is still waiting.");

            PumpUntil(() => client.Requests.Count > 1, TimeSpan.FromSeconds(5));
            Assert.AreEqual(2, client.Requests.Count);
            Complete(client.Requests[1].Answer, """{"translations":[]}""");
            PumpUntil(() => client.Requests.Count > 2, TimeSpan.FromSeconds(2.5));
            Assert.AreEqual(2, client.Requests.Count);
        }
        finally
        {
            page.ShutdownAsync().GetAwaiter().GetResult();
        }
    });

    [TestMethod]
    public void Subtitles_LateOnesAreKeptForTheirOwnLanguage() => RunOnSta(() =>
    {
        var page = new LiveTranscriptPage();
        var client = new GatedClient();
        var code = "vi";
        page.Assistant = new AiTranscriptAssistant(client);
        page.NativeLanguage = () => code;
        void Switch(string next)
        {
            code = next;
            page.RefreshNativeLanguage();
        }
        try
        {
            OpenSavedRecording(page, 1);
            ((CheckBox)page.FindName("VietnameseCheck")).IsChecked = true;
            Switch("ko");
            Complete(client.Requests[0].Answer, """{"translations":["Xin chào."]}""");
            Assert.IsNull(Shown(page));
            Assert.AreEqual(2, client.Requests.Count, "Korean starts after the running batch.");

            Switch("vi");
            Assert.AreEqual("Xin chào.", Shown(page), "The Vietnamese line was already paid for.");
            Complete(client.Requests[1].Answer, """{"translations":["안녕하세요."]}""");
            Assert.AreEqual("Xin chào.", Shown(page));
            Switch("ko");
            Assert.AreEqual("안녕하세요.", Shown(page));
            Assert.AreEqual(2, client.Requests.Count);
        }
        finally
        {
            page.ShutdownAsync().GetAwaiter().GetResult();
        }
    });

    [TestMethod]
    public void SettingsWindow_PassesTheLanguageToSwtAndTheMeetingPages() => RunOnSta(() =>
    {
        var directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var client = new GatedClient();
        var settings = AppSettings.Default with { NativeLanguage = "ko" };
        var window = new SettingsWindow(settings, _ => { }, transcriptAssistant: new AiTranscriptAssistant(client),
            swtReviewer: new AiSwtReviewer(client));
        try
        {
            T Page<T>(SettingsPageId id, string field)
            {
                window.NavigateTo(id);
                return (T)typeof(SettingsWindow).GetField(field, Hidden)!.GetValue(window)!;
            }
            var transcript = Page<LiveTranscriptPage>(SettingsPageId.LiveTranscript, "LiveTranscriptPageControl");
            var conversation = Page<ConversationPage>(SettingsPageId.Conversation, "ConversationPageControl");
            var pte = Page<PtePage>(SettingsPageId.PteSkills, "PtePageControl");
            var subtitles = (CheckBox)transcript.FindName("VietnameseCheck");
            Assert.AreEqual("Korean subtitles", subtitles.Content);
            Assert.AreEqual("ko", transcript.NativeLanguage!());
            Assert.AreEqual(false, ((ComboBox)conversation.FindName("TopicCombo")).Tag);
            Assert.AreEqual("ko", conversation.NativeLanguage!());

            // A temporary store keeps the learner's own attempts out of the test.
            var swt = (SwtPage)pte.FindName("Swt");
            swt.Begin(Core.Pte.Catalog.Seeds[0], new PteStore(directory), pte.Reviewer, TimeProvider.System);
            void Click(string name) => ((System.Windows.Controls.Primitives.ButtonBase)swt.FindName(name))
                .RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Click("Guided");
            ((TextBox)swt.FindName("Answer")).Text = "This passage explains one clear idea about learning.";
            Click("SubmitButton");
            ((CheckBox)swt.FindName("OptIn")).IsChecked = true;
            Click("Analyze");
            StringAssert.Contains(client.Requests.Single().Instruction, "explanation in Korean");

            // A later change in the draft reaches the open pages too.
            var draft = (StudyListDraft)typeof(SettingsWindow).GetField("_draft", Hidden)!.GetValue(window)!;
            draft.SetNativeLanguage("ja");
            window.UpdateSettingsFromApp(settings);
            Assert.AreEqual("Japanese subtitles", subtitles.Content);
        }
        finally
        {
            window.Close();
            if (System.IO.Directory.Exists(directory)) System.IO.Directory.Delete(directory, true);
        }
    });

    [DataTestMethod]
    [DataRow("vi", Visibility.Visible)]
    [DataRow("ko", Visibility.Collapsed)]
    public void TopicList_ShowsTheTranslatedLineOnlyForVietnamese(string code, Visibility expected) => RunOnSta(() =>
    {
        var page = new ConversationPage();
        page.NativeLanguage = () => code;
        var window = new Window { Content = page, Width = 900, Height = 700, ShowActivated = false };
        try
        {
            window.Show();
            var topics = (ComboBox)page.FindName("TopicCombo");
            topics.IsDropDownOpen = true;
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            var topic = (ConversationTopic)topics.SelectedItem;
            var item = (ComboBoxItem)topics.ItemContainerGenerator.ContainerFromItem(topic);
            // The closed box and the open list use the same template.
            foreach (var root in new DependencyObject[] { topics, item })
                Assert.AreEqual(expected, Texts(root).First(text => text.Text == topic.Vietnamese).Visibility);
            topics.IsDropDownOpen = false;
        }
        finally
        {
            window.Close();
            page.ShutdownAsync().GetAwaiter().GetResult();
        }
    });

    private static IEnumerable<TextBlock> Texts(DependencyObject parent)
    {
        for (var i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
            if (child is TextBlock text) yield return text;
            foreach (var nested in Texts(child)) yield return nested;
        }
    }

    /// <summary>Selects a saved recording without writing one to the learner's folder.</summary>
    private static void OpenSavedRecording(LiveTranscriptPage page, int count)
    {
        var lines = Enumerable.Range(0, count)
            .Select(i => new TranscriptLine(TranscriptSource.Microphone, 0, $"Line {i}.", i, i + 1, true)).ToArray();
        var view = Activator.CreateInstance(typeof(LiveTranscriptPage).GetNestedType("RecordingView", Hidden)!,
            new TranscriptRecording(Guid.NewGuid(), "Saved", DateTimeOffset.Now, count, lines))!;
        var recordings = (System.Collections.IList)typeof(LiveTranscriptPage).GetField("_recordings", Hidden)!.GetValue(page)!;
        recordings.Add(view);
        ((ListBox)page.FindName("RecordingsList")).SelectedItem = view;
    }

    private static string? Shown(LiveTranscriptPage page)
    {
        var line = ((ItemsControl)page.FindName("LinesList")).Items[0]!;
        return (string?)line.GetType().GetProperty("Translation")!.GetValue(line);
    }

    private static void PumpUntil(Func<bool> done, TimeSpan limit)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (!done() && clock.Elapsed < limit)
        {
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Thread.Sleep(20);
        }
    }

    private static void Set(ConversationPage page, string field, object? value) =>
        typeof(ConversationPage).GetField(field, Hidden)!.SetValue(page, value);

    private static object? Get(ConversationPage page, string field) =>
        typeof(ConversationPage).GetField(field, Hidden)!.GetValue(page);

    // Without a context the assistant resumes inline and only the page's continuation is queued, so one pump is enough.
    private static void Complete(TaskCompletionSource<string> answer, string json)
    {
        var context = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        answer.SetResult(json);
        SynchronizationContext.SetSynchronizationContext(context);
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
    }

    private static void RunOnSta(Action action)
    {
        Exception? exception = null;
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
            try { action(); }
            catch (Exception caught) { exception = caught; }
            finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (exception is not null) Assert.Fail(exception.ToString());
    }
}
