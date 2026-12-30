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

    [TestMethod]
    public void EmptyCheck_ThenTyping_ThenTip_KeepsTheText()
    {
        RunSta(() =>
        {
            var (page, _, _, _) = Create();
            var answer = (TextBox)page.FindName("AnswerBox");
            page.CheckCurrentText();
            Flush(page);
            Assert.AreEqual(PteWritingState.Error, page.Session!.State);
            answer.Text = "Last weekend I visited my grandmother and we cooked dinner together.";
            page.RevealNextTip();
            Flush(page);
            Assert.AreEqual(1, page.Session.TipsRevealed);
            Assert.AreEqual("Last weekend I visited my grandmother and we cooked dinner together.", answer.Text);
            page.Dispose();
        });
    }

    [TestMethod]
    public void FailedCheck_ThenEditing_ThenTip_KeepsTheEditedText()
    {
        RunSta(() =>
        {
            var (page, coach, _, _) = Create();
            coach.ReviewFailure = new InvalidOperationException("Groq is busy.");
            var answer = (TextBox)page.FindName("AnswerBox");
            answer.Text = "First version.";
            page.CheckCurrentText();
            Flush(page);
            Assert.AreEqual(PteWritingState.Error, page.Session!.State);
            Assert.AreEqual("First version.", answer.Text, "the text survives the failed review");
            answer.Text = "Second, longer version of my answer.";
            page.RevealNextTip();
            Flush(page);
            Assert.AreEqual("Second, longer version of my answer.", answer.Text);
            page.Dispose();
        });
    }

    [TestMethod]
    public void FailedNewSituation_AfterAFailedCheck_KeepsTheEditedText()
    {
        RunSta(() =>
        {
            var (page, coach, _, _) = Create();
            coach.ReviewFailure = new InvalidOperationException("Groq is busy.");
            var answer = (TextBox)page.FindName("AnswerBox");
            answer.Text = "First version.";
            page.CheckCurrentText();
            Flush(page);
            answer.Text = "Second version.";
            coach.GenerateFailure = new InvalidOperationException("Groq is busy.");
            page.NewSituationAsync().GetAwaiter().GetResult();
            Flush(page);
            Assert.AreEqual(PteWritingState.Error, page.Session!.State);
            Assert.AreEqual("Second version.", answer.Text);
            page.Dispose();
        });
    }

    [TestMethod]
    public void CheckAfterAReview_IsDisabledAndSavesNoDuplicate()
    {
        RunSta(() =>
        {
            var (page, coach, library, _) = Create();
            var check = (Button)page.FindName("CheckButton");
            Assert.IsTrue(check.IsEnabled, "Check works while writing");
            ((TextBox)page.FindName("AnswerBox")).Text = "Last weekend I visited my grandmother.";
            page.CheckCurrentText();
            Flush(page);
            Assert.AreEqual(PteWritingState.Reviewed, page.Session!.State);
            Assert.IsFalse(check.IsEnabled, "Check is off once the text is reviewed");
            page.CheckCurrentText();
            Flush(page);
            Assert.AreEqual(1, coach.ReviewCalls);
            Assert.AreEqual(1, library.Current.Tasks.Single().Attempts.Count);
            page.Session.Retry(page.Session.Task!.Id);
            Flush(page);
            Assert.IsTrue(check.IsEnabled, "Viết lại turns Check back on");
            page.Dispose();
        });
    }

    [TestMethod]
    public void EasyTextOutsideTheFormBand_ShowsTheCapWarningAndPracticeScore()
    {
        RunSta(() =>
        {
            var (page, _, _, _) = Create();
            ((TextBox)page.FindName("AnswerBox")).Text = "I visited my grandmother.";
            page.CheckCurrentText();
            Flush(page);
            var texts = Texts((PteReviewPanel)page.FindName("ReviewPanel"));
            Assert.IsTrue(texts.Any(text => text.StartsWith("Practice score ", StringComparison.Ordinal)));
            CollectionAssert.Contains(texts, "Score capped at 50: write 40–80 words");
            page.Dispose();
        });
    }

    [TestMethod]
    public void Tips_FollowTheAvailableTiers()
    {
        RunSta(() =>
        {
            var coach = new StubCoach { Tips = new WritingTips([], "Use the past simple.", "Last weekend, I") };
            var (page, _, _, _) = Create(coach);
            page.RevealNextTip();
            Flush(page);
            var tips = ((ItemsControl)page.FindName("TipsList")).Items.Cast<string>().ToList();
            CollectionAssert.AreEqual(new[] { "Guide: Use the past simple." }, tips);
            page.Dispose();
        });
    }

    [TestMethod]
    public void PreviousAttempt_IsShownOnlyWhenWritingAgain()
    {
        RunSta(() =>
        {
            var (page, _, _, _) = Create();
            var previous = (Expander)page.FindName("PreviousAttemptBox");
            ((TextBox)page.FindName("AnswerBox")).Text = "Last weekend I visited my grandmother.";
            page.CheckCurrentText();
            Flush(page);
            Assert.AreEqual(Visibility.Collapsed, previous.Visibility, "the attempt just reviewed is not its own previous attempt");
            Click(page, "RetryButton");
            Flush(page);
            Assert.AreEqual(Visibility.Visible, previous.Visibility);
            page.Dispose();
        });
    }

    [TestMethod]
    public void ExplanationLanguage_IsReadFromSettingsAtCheckAndRetry()
    {
        RunSta(() =>
        {
            var (page, coach, _, draft) = Create();
            draft.SetWritingExplanationLanguage(WritingExplanationLanguage.Native);
            ((TextBox)page.FindName("AnswerBox")).Text = "Last weekend I visited my grandmother.";
            page.CheckCurrentText();
            Flush(page);
            Assert.AreEqual(WritingExplanationLanguage.Native, coach.LastLanguage, "Check uses the current setting");
            page.Dispose();

            var (retryPage, _, _, retryDraft) = Create();
            retryDraft.SetWritingExplanationLanguage(WritingExplanationLanguage.Native);
            Click(retryPage, "RetryButton");
            Assert.AreEqual(WritingExplanationLanguage.Native, retryPage.Session!.Language, "Viết lại uses the current setting");
            retryPage.Dispose();
        });
    }

    [TestMethod]
    public void Delete_ClearsTheDetailsAndResetsTheOpenSituation()
    {
        RunSta(() =>
        {
            var (page, _, library, _) = Create();
            Click(page, "HistoryTab");
            var list = (ListBox)page.FindName("TaskList");
            list.SelectedIndex = 0;
            Assert.AreEqual("A test situation", ((TextBlock)page.FindName("DetailTitle")).Text);
            Click(page, "DeleteButton");
            Click(page, "DeleteButton");
            Flush(page);
            Assert.AreEqual(0, library.Current.Tasks.Count);
            Assert.AreEqual(string.Empty, ((TextBlock)page.FindName("DetailTitle")).Text);
            Assert.AreEqual(string.Empty, ((TextBlock)page.FindName("DetailSituation")).Text);
            Assert.AreEqual(0, ((ItemsControl)page.FindName("AttemptsList")).Items.Count);
            Assert.AreEqual(PteWritingState.Idle, page.Session!.State, "nothing can be checked against a deleted situation");
            Assert.IsNull(page.Session.Task);
            page.Dispose();
        });
    }

    [TestMethod]
    public void History_ShowsEachAttemptsReviewAndHidesAnEmptyRepeatLine()
    {
        RunSta(() =>
        {
            var (page, _, _, _) = Create();
            ((TextBox)page.FindName("AnswerBox")).Text = "Last weekend I visited my grandmother.";
            page.CheckCurrentText();
            Flush(page);
            Click(page, "HistoryTab");
            ((ListBox)page.FindName("TaskList")).SelectedIndex = 0;
            var row = ((ItemsControl)page.FindName("AttemptsList")).Items.Cast<PteAttemptRow>().Single();
            Assert.AreEqual("Last weekend I visited my grandmother.", row.Text);
            Assert.AreEqual("A model answer.", row.Review.ModelAnswer);
            StringAssert.StartsWith(row.Review.Score, "Practice score ");
            Assert.AreEqual(Visibility.Collapsed, ((TextBlock)page.FindName("RepeatedText")).Visibility);
            page.Dispose();
        });
    }

    [TestMethod]
    public void HistoryRenderQueuedBeforeDispose_DoesNothing()
    {
        RunSta(() =>
        {
            var (page, coach, library, _) = Create();
            var list = (ListBox)page.FindName("TaskList");
            var before = list.Items.Count;
            library.AddTask(coach.GenerateAsync(new PteGenerateRequest(new WritingTopic("daily-life", "Daily life"), WritingLevel.Easy, WritingExplanationLanguage.English, [])).Result);
            page.Dispose();
            Flush(page);
            Assert.AreEqual(before, list.Items.Count);
        });
    }

    private static (PteWritingPage Page, StubCoach Coach, PteWritingLibrary Library, StudyListDraft Draft) Create(StubCoach? coach = null)
    {
        var page = new PteWritingPage();
        var stub = coach ?? new StubCoach();
        var library = PteWritingLibrary.InMemory();
        var draft = new StudyListDraft(AppSettings.Default, _ => { });
        page.Initialize(draft, stub, library, WritingHistoryBook.InMemory());
        page.NewSituationAsync().GetAwaiter().GetResult();
        Flush(page);
        return (page, stub, library, draft);
    }

    private static void Click(FrameworkElement page, string name) =>
        ((Button)page.FindName(name)).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));

    [TestMethod]
    public void TopicChips_SelectSeveral_AndNewSituationUsesOneOfThem()
    {
        RunSta(() =>
        {
            var page = new PteWritingPage();
            var draft = new StudyListDraft(AppSettings.Default with { SelectedWritingTopicKeys = [] }, _ => { });
            page.Initialize(draft, new StubCoach(), PteWritingLibrary.InMemory(), WritingHistoryBook.InMemory());
            var chips = ((WrapPanel)page.FindName("TopicPanel")).Children.OfType<System.Windows.Controls.Primitives.ToggleButton>().ToList();
            Assert.AreEqual(WritingTopicRules.AllTopics(draft.Settings).Count, chips.Count);

            foreach (var chip in chips.Skip(1).Take(2))
            {
                chip.IsChecked = true;
                chip.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            }
            var picked = chips.Skip(1).Take(2).Select(chip => (string)chip.Tag).ToArray();
            CollectionAssert.AreEquivalent(picked, draft.Settings.SelectedWritingTopicKeys.ToArray());

            for (var i = 0; i < 4; i++)
            {
                page.NewSituationAsync().GetAwaiter().GetResult();
                CollectionAssert.Contains(picked, page.Session!.Task!.TopicKey);
            }
            page.Dispose();
        });
    }

    [TestMethod]
    public void NativeLanguage_ReachesBothCallsAndTheTranslationKeepsItsOwn()
    {
        RunSta(() =>
        {
            var page = new PteWritingPage();
            var coach = new StubCoach { Translation = "번역" };
            var draft = new StudyListDraft(AppSettings.Default with { NativeLanguage = "ko" }, _ => { });
            page.Initialize(draft, coach, PteWritingLibrary.InMemory(), WritingHistoryBook.InMemory());
            void Pump() => System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            var expander = (Expander)page.FindName("TranslationExpander");

            page.NewSituationAsync().GetAwaiter().GetResult();
            Pump();
            Assert.AreEqual("ko", coach.LastNative);
            Assert.AreEqual("Korean translation", expander.Header);

            draft.SetNativeLanguage("ja");
            ((TextBox)page.FindName("AnswerBox")).Text = "I went home and I felt happy.";
            page.CheckCurrentText();
            Pump();
            Assert.AreEqual("ja", coach.LastNative, "The review explains in the language set now.");
            Assert.AreEqual("Korean translation", expander.Header, "The shown translation is still Korean.");
            page.Dispose();
        });
    }

    [TestMethod]
    public void Labels_AreEnglish()
    {
        RunSta(() =>
        {
            var page = new PteWritingPage();
            Assert.AreEqual("Write", ((Button)page.FindName("WriteTab")).Content);
            Assert.AreEqual("History", ((Button)page.FindName("HistoryTab")).Content);
            Assert.AreEqual("Write again", ((Button)page.FindName("RetryButton")).Content);
            Assert.AreEqual("Vietnamese translation", ((Expander)page.FindName("TranslationExpander")).Header);
            Assert.AreEqual("Previous attempt", ((Expander)page.FindName("PreviousAttemptBox")).Header);
            page.Dispose();
        });
    }

    private static PteReview FullReview() => new()
    {
        OverallComment = "Watch the past simple.",
        CriterionScores = [new PteCriterionScore(PteCriterion.GrammarTense, 60)],
        SentenceReviews =
        [
            new PteSentenceReview("Last weekend I go to the park.", "Last weekend I went to the park.")
            {
                Issues = [new WritingIssue(WritingIssueType.Grammar, "go", "went", "Finished action.") { Tag = WritingSkillTag.Tense }]
            },
            new PteSentenceReview("It was fun.", "It was fun.")
        ],
        TenseParts = [new PteTensePart("1–2", "Past simple", "Finished.", false) { Used = "Present simple" }],
        StructureComment = "Good order.",
        Plan = [new PtePlanStep("Opening", "Say when.", "Past simple", "Last Sunday I ...", "1", PtePlanStatus.Good, "")],
        ImprovedText = "Last weekend I went to the park. It was fun.",
        ModelAnswer = "A model answer."
    };

    private static readonly string[] AllSections =
        ["Score", "Mistakes to fix (1)", "Your sentences", "Tense guide", "How to organize it", "Your text, improved", "Model answer"];

    [TestMethod]
    public void Review_ShowsTheSevenSectionsInOrder_WithTheModelAnswerFolded()
    {
        RunSta(() =>
        {
            var (page, _, _, _) = Create(new StubCoach { Review = FullReview() });
            ((TextBox)page.FindName("AnswerBox")).Text = "Last weekend I go to the park. It was fun.";
            page.CheckCurrentText();
            Flush(page);

            var panel = (PteReviewPanel)page.FindName("ReviewPanel");
            Assert.AreEqual(Visibility.Visible, panel.Visibility);
            CollectionAssert.AreEqual(AllSections, panel.SectionTitles.ToArray());
            var model = LogicalDescendants(panel).OfType<Expander>().Single();
            Assert.IsFalse(model.IsExpanded, "the model answer is folded by default");
            var texts = Texts(panel);
            CollectionAssert.Contains(texts, "you used Present simple");
            CollectionAssert.Contains(texts, "your sentence 1 · good");
            CollectionAssert.Contains(texts, "Your ideas, corrected and reorganized");
            CollectionAssert.Contains(texts, "Last weekend I went to the park. It was fun.");
            Assert.IsFalse(((Button)page.FindName("CheckButton")).IsEnabled, "a reviewed text is checked once");
            Assert.AreEqual("Last weekend I go to the park. It was fun.", ((TextBox)page.FindName("AnswerBox")).Text, "the text is never wiped");

            // A same-state re-render (any session change) keeps the model answer the learner opened.
            model.IsExpanded = true;
            typeof(PteWritingPage).GetMethod("RenderSession", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(page, null);
            Flush(page);
            Assert.IsTrue(LogicalDescendants(panel).OfType<Expander>().Single().IsExpanded);

            Click(page, "RetryButton");
            Flush(page);
            Assert.AreEqual(Visibility.Collapsed, panel.Visibility);
            Assert.AreEqual(0, panel.SectionTitles.Count, "Write again drops the old review");
            page.Dispose();
        });
    }

    [TestMethod]
    public void Review_AnOldStyleReviewShowsOnlyTheSectionsItHas()
    {
        RunSta(() =>
        {
            var (page, _, _, _) = Create();
            ((TextBox)page.FindName("AnswerBox")).Text = "Last weekend I visited my grandmother.";
            page.CheckCurrentText();
            Flush(page);

            CollectionAssert.AreEqual(new[] { "Score", "Model answer" }, ((PteReviewPanel)page.FindName("ReviewPanel")).SectionTitles.ToArray());
            page.Dispose();
        });
    }

    [TestMethod]
    public void History_DrawsEachAttemptWithTheSameRenderer()
    {
        RunSta(() =>
        {
            var (page, _, _, _) = Create(new StubCoach { Review = FullReview() });
            var window = new Window { Content = page, Width = 900, Height = 700, Left = -10000, ShowActivated = false };
            window.Show();
            ((TextBox)page.FindName("AnswerBox")).Text = "Last weekend I go to the park. It was fun.";
            page.CheckCurrentText();
            Flush(page);
            Click(page, "HistoryTab");
            ((ListBox)page.FindName("TaskList")).SelectedIndex = 0;
            var attempts = (ItemsControl)page.FindName("AttemptsList");
            attempts.UpdateLayout();
            var expander = VisualDescendants(attempts).OfType<Expander>().First();
            expander.IsExpanded = true;
            attempts.UpdateLayout();

            var panel = VisualDescendants(expander).OfType<PteReviewPanel>().Single();
            CollectionAssert.AreEqual(AllSections, panel.SectionTitles.ToArray());
            page.Dispose();
            window.Close();
        });
    }

    private static IEnumerable<DependencyObject> LogicalDescendants(DependencyObject root)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            yield return child;
            foreach (var descendant in LogicalDescendants(child))
                yield return descendant;
        }
    }

    private static IEnumerable<DependencyObject> VisualDescendants(DependencyObject root)
    {
        for (var i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var descendant in VisualDescendants(child))
                yield return descendant;
        }
    }

    private static List<string> Texts(DependencyObject root) =>
        LogicalDescendants(root).OfType<TextBlock>().Select(text => text.Text).ToList();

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
        public Exception? GenerateFailure { get; set; }
        public Exception? ReviewFailure { get; set; }
        public WritingTips Tips { get; set; } = new([new WritingVocabularyHint("bà", "grandmother", "noun")], "Use the past simple.", "Last weekend, I");
        public int ReviewCalls { get; private set; }
        public PteReview? Review { get; set; }
        public WritingExplanationLanguage? LastLanguage { get; private set; }
        public string? LastNative { get; private set; }
        public string Translation { get; init; } = string.Empty;

        public Task<PteTask> GenerateAsync(PteGenerateRequest request, CancellationToken cancellationToken = default)
        {
            LastLanguage = request.Language;
            LastNative = request.NativeLanguage;
            if (GenerateFailure is not null) return Task.FromException<PteTask>(GenerateFailure);
            return Task.FromResult(new PteTask
            {
                Id = Guid.NewGuid(), CreatedAt = DateTimeOffset.Now, Level = request.Level,
                TopicKey = request.Topic.Key, TopicName = request.Topic.Name, Title = "A test situation", Situation = "Write a short answer.",
                Points = ["Say what happened", "Say how you felt"],
                Tips = Tips, VietnameseTranslation = Translation, TranslationLanguage = request.NativeLanguage
            });
        }

        public Task<PteReview> ReviewAsync(PteTask task, string text, WritingExplanationLanguage language, CancellationToken cancellationToken = default,
            string nativeLanguage = MeaningLanguages.Vietnamese)
        {
            ReviewCalls++;
            LastLanguage = language;
            LastNative = nativeLanguage;
            if (ReviewFailure is not null) return Task.FromException<PteReview>(ReviewFailure);
            return Task.FromResult(Review ?? new PteReview { OverallComment = "Reviewed.", ModelAnswer = "A model answer." });
        }
    }
}
