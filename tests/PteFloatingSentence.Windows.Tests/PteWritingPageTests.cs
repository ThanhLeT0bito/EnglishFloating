using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows.Tests;

[TestClass]
[DoNotParallelize]
public sealed class PteWritingPageTests
{
    [TestMethod]
    public void InitializeTwice_ThrowsAndDisposeUnsubscribesFromLibrary()
    {
        RunSta(() =>
        {
            var page = new PteWritingPage();
            var library = PteWritingLibrary.InMemory();
            var history = WritingHistoryBook.InMemory();
            var draft = new StudyListDraft(AppSettings.Default, _ => { });
            page.SetLevel(WritingLevel.Easy);
            page.Initialize(draft, new StubCoach(), library, history);
            Assert.ThrowsException<InvalidOperationException>(() => page.Initialize(draft, new StubCoach(), library, history));
            page.Dispose();
            var changed = typeof(PteWritingLibrary).GetField("Changed", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(library) as Delegate;
            Assert.IsNull(changed);
        });
    }

    [TestMethod]
    public void CounterColor_FollowsCurrentTextRange()
    {
        RunSta(() =>
        {
            var page = new PteWritingPage();
            var library = PteWritingLibrary.InMemory();
            page.SetLevel(WritingLevel.Easy);
            page.Initialize(new StudyListDraft(AppSettings.Default, _ => { }), new StubCoach(), library, WritingHistoryBook.InMemory());
            var answer = (TextBox)page.FindName("AnswerBox");
            answer.Text = string.Join(' ', Enumerable.Repeat("word", 45));
            var counter = (TextBlock)page.FindName("CounterText");
            Assert.AreEqual(PteWritingPresentation.RangeColor(PteRangeState.Inside), counter.Foreground.ToString());
            page.Dispose();
        });
    }

    [TestMethod]
    public void Timer_StopsWhenPageIsHidden()
    {
        RunSta(() =>
        {
            var page = new PteWritingPage();
            page.Initialize(new StudyListDraft(AppSettings.Default, _ => { }), new StubCoach(), PteWritingLibrary.InMemory(), WritingHistoryBook.InMemory());
            var window = new Window { Content = page, Width = 400, Height = 300 };
            window.Show();
            page.NewSituationAsync().GetAwaiter().GetResult();
            ((CheckBox)page.FindName("TimerToggle")).IsChecked = true;
            ((TextBox)page.FindName("AnswerBox")).Text = "I wrote a short answer.";
            Assert.IsTrue(page.TimerIsRunning);
            page.Visibility = Visibility.Collapsed;
            Assert.IsFalse(page.TimerIsRunning);
            page.Dispose();
            window.Close();
        });
    }

    [TestMethod]
    public void SettingsWindow_RoutesPteRoadmapApplyAndCompletesOnCheckedAttempt()
    {
        RunSta(() =>
        {
            var step = new RoadmapStep(RoadmapStepKind.Apply, null,
                new RoadmapPractice(WritingPracticeMode.PteWriting, WritingLevel.Easy), 1, []);
            var session = new RoadmapSession(WritingRoadmap.All[5], [step], DateTimeOffset.Now);
            var window = new SettingsWindow(AppSettings.Default, _ => { }, pteWritingCoach: new StubCoach(), pteWritingLibrary: PteWritingLibrary.InMemory());
            typeof(SettingsWindow).GetField("_roadmapSession", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(window, session);
            typeof(SettingsWindow).GetMethod("RunCurrentStep", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(window, null);
            Assert.AreEqual(SettingsPageId.PteWriting, window.SelectedPage);
            var page = (PteWritingPage)window.FindName("PteWritingPageControl");
            Assert.IsNotNull(page.Session?.Task);
            ((TextBox)page.FindName("AnswerBox")).Text = "I wrote about my weekend.";
            page.CheckCurrentText();
            Assert.IsTrue(session.IsCurrentDone);
            window.Close();
        });
    }

    [TestMethod]
    public void RevealTip_KeepsTheTextBeingWritten()
    {
        RunSta(() =>
        {
            var page = new PteWritingPage();
            page.Initialize(new StudyListDraft(AppSettings.Default, _ => { }), new StubCoach(), PteWritingLibrary.InMemory(), WritingHistoryBook.InMemory());
            page.NewSituationAsync().GetAwaiter().GetResult();
            Flush(page);
            var answer = (TextBox)page.FindName("AnswerBox");
            answer.Text = "Last weekend I visit my grandmother.";
            page.RevealNextTip();
            Flush(page);
            Assert.AreEqual(1, page.Session!.TipsRevealed);
            Assert.AreEqual("Last weekend I visit my grandmother.", answer.Text);
            page.Dispose();
        });
    }

    [TestMethod]
    public void Retry_StartsWithAnEmptyBox()
    {
        RunSta(() =>
        {
            var page = new PteWritingPage();
            page.Initialize(new StudyListDraft(AppSettings.Default, _ => { }), new StubCoach(), PteWritingLibrary.InMemory(), WritingHistoryBook.InMemory());
            page.NewSituationAsync().GetAwaiter().GetResult();
            Flush(page);
            var answer = (TextBox)page.FindName("AnswerBox");
            answer.Text = "Last weekend I visited my grandmother.";
            page.CheckCurrentText();
            Flush(page);
            Assert.AreEqual(PteWritingState.Reviewed, page.Session!.State);
            page.Session.Retry(page.Session.Task!.Id);
            Flush(page);
            Assert.AreEqual(string.Empty, answer.Text);
            page.Dispose();
        });
    }

    [TestMethod]
    public void Delete_ArmedOnOneSituation_DoesNotDeleteAnotherWithOneClick()
    {
        RunSta(() =>
        {
            var page = new PteWritingPage();
            var library = PteWritingLibrary.InMemory();
            page.Initialize(new StudyListDraft(AppSettings.Default, _ => { }), new StubCoach(), library, WritingHistoryBook.InMemory());
            page.NewSituationAsync().GetAwaiter().GetResult();
            page.NewSituationAsync().GetAwaiter().GetResult();
            Flush(page);
            var list = (ListBox)page.FindName("TaskList");
            var delete = (Button)page.FindName("DeleteButton");
            Assert.AreEqual(2, list.Items.Count);
            list.SelectedIndex = 0;
            delete.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            list.SelectedIndex = 1;
            delete.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Flush(page);
            Assert.AreEqual(2, library.Current.Tasks.Count);
            page.Dispose();
        });
    }

    private static void Flush(DependencyObject owner) =>
        owner.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);

    private static void RunSta(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() => { try { action(); } catch (Exception exception) { error = exception; } });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
    }

    private sealed class StubCoach : IPteWritingCoach
    {
        public Task<PteTask> GenerateAsync(PteGenerateRequest request, CancellationToken cancellationToken = default) => Task.FromResult(new PteTask
        {
            Id = Guid.NewGuid(), CreatedAt = DateTimeOffset.Now, Level = request.Level,
            TopicKey = request.Topic.Key, TopicName = request.Topic.Name, Title = "A test situation", Situation = "Write a short answer.",
            Points = ["Say what happened", "Say how you felt"],
            Tips = new WritingTips([new WritingVocabularyHint("bà", "grandmother", "noun")], "Use the past simple.", "Last weekend, I")
        });
        public Task<PteReview> ReviewAsync(PteTask task, string text, WritingExplanationLanguage language, CancellationToken cancellationToken = default) => Task.FromResult(PteReview.Empty);
    }
}
