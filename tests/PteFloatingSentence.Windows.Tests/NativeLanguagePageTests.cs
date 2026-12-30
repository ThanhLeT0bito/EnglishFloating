using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows.Tests;

/// <summary>What the meeting pages do when the learner's language changes while they are open.</summary>
[TestClass]
public sealed class NativeLanguagePageTests
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    /// <summary>Answers only when the test says so, to reproduce late results.</summary>
    private sealed class GatedClient : IJsonLlmClient
    {
        public List<(string Data, TaskCompletionSource<string> Answer)> Requests { get; } = [];
        public bool HasKey => true;
        public string ProviderName => "Test";
        public Task<string> GenerateJsonAsync(string systemInstruction, string userText, object responseSchema,
            double? temperature = null, CancellationToken cancellationToken = default)
        {
            var answer = new TaskCompletionSource<string>();
            Requests.Add((userText, answer));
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
