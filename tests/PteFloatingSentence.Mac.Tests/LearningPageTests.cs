using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PteFloatingSentence.Core;
using PteFloatingSentence.Mac.Infrastructure;
using PteFloatingSentence.Windows;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Mac.Tests;

public sealed partial class SentenceWindowRenderTests
{
    private static IEnumerable<T> Visible<T>(Control root) where T : Control
    {
        Dispatcher.UIThread.RunJobs();
        return root.GetVisualDescendants().OfType<T>().Where(c => c.IsEffectivelyVisible);
    }

    private static void Press(Control root, string label)
    {
        var button = Visible<Button>(root).First(b => Equals(b.Content, label));
        Assert.IsTrue(button.IsEffectivelyEnabled, label);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    private static void SendKey(Window window, PhysicalKey key)
    {
        window.KeyPressQwerty(key, RawInputModifiers.None);
        window.KeyReleaseQwerty(key, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
    }

    [TestMethod]
    public void Sentence_ClickSecondWordRestoresAndHighlightsHiddenPhrase()
    {
        var item = new VocabularyItem(Guid.NewGuid(), "boarding pass", "boarding pass", "A ticket", "Show your boarding pass.",
            Status: VocabularyStatus.Ready, IsHidden: true);
        var list = StudyListRules.ActiveList(AppSettings.Default) with
        {
            Sentences = [new StudySentence(Guid.NewGuid(), "Your boarding pass.", Vocabulary: [item])]
        };
        var controller = new MacAppController(AppSettings.Default with { StudyLists = [list], ShowVocabularyCards = true }, _ => {});
        using var workflow = new VocabularyWorkflow(new NoopExplainer(), () => controller.Settings, controller.Update);
        var window = new SentenceWindow(controller, workflow, () => {});
        window.Show();
        try
        {
            var text = Visible<SelectableTextBlock>(window).Single();
            var rect = text.TextLayout.HitTestTextPosition(15);
            var point = text.TranslatePoint(rect.Center, window)!.Value;
            window.MouseMove(point);
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            Assert.IsFalse(controller.CurrentSentence!.Vocabulary.Single().IsHidden);
            Assert.IsTrue(Visible<TextBlock>(window).Any(t => t.Text == item.Meaning));
            Press(window, "Hide");
            Assert.IsTrue(controller.CurrentSentence!.Vocabulary.Single().IsHidden);
            controller.SetDisplayPreferences(true, false, false);
            Assert.IsFalse(Visible<Button>(window).Any(b => Equals(b.Content, "Hide")));
        }
        finally { window.Close(); }
    }

    [TestMethod]
    public void Flashcards_StudyAndSelfGradeKeyboard()
    {
        using var audio = new TestPlayback();
        var controller = new MacAppController(AppSettings.Default, _ => {});
        var page = new FlashcardSettingsPage(controller, audio: audio);
        var window = new Window { Content = page, Width = 800, Height = 650 };
        window.Show();
        try
        {
            CreateDeck(page);
            Field(page, "Phrase").Text = "borrow";
            Field(page, "Meaning").Text = "Take temporarily";
            Field(page, "Example").Text = "Borrow a pen.";
            FlashClick(page, "Save");
            FlashClick(page, "Start Studying");
            SendKey(window, PhysicalKey.A);
            Assert.AreEqual(1, audio.Clicks);
            window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
            Assert.IsTrue(Visible<Button>(page).Single(b => Equals(b.Content, "Hard")).IsEnabled, "Space down");
            window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
            var hard = Visible<Button>(page).Single(b => Equals(b.Content, "Hard"));
            Assert.IsTrue(hard.IsEnabled, "Space must reveal the back");
            SendKey(window, PhysicalKey.NumPad2);
            Assert.IsFalse(Visible<Button>(page).Single(b => Equals(b.Content, "Hard")).IsEnabled);
            SendKey(window, PhysicalKey.Escape);
            FlashClick(page, "✓ Check words");
            Press(page, "◉");
            Assert.IsTrue(Field(page, "Answer").IsFocused);
            SendKey(window, PhysicalKey.Digit2);
            Assert.IsTrue(Visible<Button>(page).Any(b => Equals(b.Content, "See result (Enter)")));
            SendKey(window, PhysicalKey.Enter);
            Assert.IsTrue(Visible<Button>(page).Any(b => Equals(b.Content, "Retry missed")));
            FlashClick(page, "Exit Check (Esc)");
            FlashClick(page, "Save changes");
            Assert.AreEqual(2, controller.Settings.FlashcardProgress.Single().ReviewCount);
        }
        finally { window.Close(); }
    }

    [TestMethod]
    public void AiReview_RetryWaitsForValidResult()
    {
        var review = new SentenceReviewWindow("I go home.", []);
        var retries = 0;
        review.RetryRequested += () => retries++;
        review.Show();
        try
        {
            review.SetLoading();
            review.SetError("Offline");
            Press(review, "Retry");
            Assert.AreEqual(1, retries);
            Assert.IsFalse(Visible<Button>(review).Any(b => Equals(b.Content, "Retry")));
            var confirm = Visible<Button>(review).Single(b => Equals(b.Content, "Confirm & add"));
            Assert.IsFalse(confirm.IsEnabled);
            review.SetProposal(["I go", "home."]);
            Assert.IsTrue(confirm.IsEnabled);
        }
        finally { review.Close(); }
    }

    [TestMethod]
    public void OverlayMenus_RestoreAndSwitchModes()
    {
        var controller = new MacAppController(AppSettings.Default, _ => {});
        controller.SetDisplayPreferences(false, true, false);
        var launcher = new LauncherWindow(() => {}, () => controller.Update(controller.Settings with { ShowSentenceOverlay = true }));
        var writing = new FloatingWritingWindow(controller, new LearningCoach(), WritingHistoryBook.InMemory(), null, _ => {},
            startPractice: () => controller.MoveCurrentSentence(1), openSettings: () => {}, quit: () => {});
        var started = false;
        var practice = new PracticeWindow(controller, () => {}, _ => {}, startWriting: () => started = true, quit: () => {});
        static void Choose(Window window, string header)
        {
            var menu = ((Control)window.Content!).ContextMenu!;
            var item = menu.Items.OfType<MenuItem>().Single(m => Equals(m.Header, header));
            item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        }
        try
        {
            Choose(launcher, "Restore Overlay");
            Assert.IsFalse(controller.ShowLauncher);
            Assert.IsTrue(controller.Settings.ShowVocabularyCards);
            Choose(practice, "Start Writing");
            Assert.IsTrue(started);
            writing.StartAsync(default).GetAwaiter().GetResult();
            Choose(writing, "Exit Writing");
            Assert.IsFalse(writing.IsVisible);
        }
        finally { launcher.Close(); practice.Close(); writing.Close(); }
    }

    [TestMethod]
    public void FloatingWriting_ClosingDuringCheckIgnoresLateFeedback()
    {
        var controller = new MacAppController(AppSettings.Default with { WritingAutoPlayCorrected = true }, _ => {});
        var pending = new TaskCompletionSource<WritingFeedback>();
        var coach = new LearningCoach { PendingCheck = pending };
        using var audio = new TestPlayback();
        var history = WritingHistoryBook.InMemory();
        var window = new FloatingWritingWindow(controller, coach, history, audio, _ => {});
        try
        {
            window.StartAsync(default).GetAwaiter().GetResult();
            var input = Visible<TextBox>(window).Single(t => t.Name == "WritingAnswer");
            input.Text = "I study.";
            Press(window, "Check");
            Assert.IsTrue(input.IsReadOnly);
            window.Stop();
            pending.SetResult(new WritingFeedback(100, WritingVerdict.Correct, "I study.", null, "Good", []));
            Dispatcher.UIThread.RunJobs();
            Assert.AreEqual(0, history.Current.Checks.Count);
            Assert.AreEqual(0, audio.Clicks);
            window.StartAsync(default).GetAwaiter().GetResult();
            Assert.AreEqual("I study.", input.Text);
            Assert.IsFalse(input.IsReadOnly);
            Press(window, "Check");
            Assert.AreEqual(1, history.Current.Checks.Count);
        }
        finally { window.Stop(); window.Close(); }
    }

    [TestMethod]
    public void FloatingWriting_DelayedTwoLinePromptKeepsFrameAndOptionsVisible()
    {
        const string question = "Khi tôi đặt vé máy bay, giá vé đã giảm đáng kể so với tháng trước.";
        var pending = new TaskCompletionSource<WritingPrompt>();
        var controller = new MacAppController(AppSettings.Default, _ => {});
        var window = new FloatingWritingWindow(controller, new LearningCoach { PendingPrompt = pending },
            WritingHistoryBook.InMemory(), null, _ => {});
        try
        {
            var load = window.StartAsync(default);
            Dispatcher.UIThread.RunJobs();
            var waiting = window.ClientSize;
            pending.SetResult(new WritingPrompt(question, "When I booked my flight, fares had fallen.", "Travel",
                WritingLevel.Medium, WritingTips.Empty) { Call = new AiCallInfo("Groq", "openai/gpt-oss-120b", TimeSpan.FromSeconds(9.3), 1) });
            Dispatcher.UIThread.RunJobs();
            Assert.IsTrue(load.IsCompletedSuccessfully);
            Assert.AreEqual(waiting, window.ClientSize);
            var prompt = Visible<TextBlock>(window).Single(t => t.Text == question);
            var meta = Visible<TextBlock>(window).Single(t => t.Text?.Contains("openai/gpt-oss-120b") == true);
            Assert.IsTrue(meta.TranslatePoint(default, window)!.Value.X >= prompt.TranslatePoint(default, window)!.Value.X + prompt.Bounds.Width);
            var toggle = Visible<Button>(window).Single(b => b.Name == "WritingOptions");
            Assert.IsTrue(toggle.TranslatePoint(new Point(0, toggle.Bounds.Height), window)!.Value.Y <= window.ClientSize.Height - 12);
            toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Assert.IsTrue(window.ClientSize.Height > waiting.Height);
            Visible<Button>(window).Single(b => b.Name == "WritingOptions").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Assert.AreEqual(waiting, window.ClientSize);
        }
        finally { window.Stop(); window.Close(); }
    }

    [TestMethod]
    public void FloatingWriting_ListenEscapeAndReopenKeepDraftAndCaret()
    {
        var controller = new MacAppController(AppSettings.Default with { WritingPracticeMode = WritingPracticeMode.Dictation }, _ => {});
        using var audio = new TestPlayback();
        var history = WritingHistoryBook.InMemory();
        var active = false;
        var window = new FloatingWritingWindow(controller, new LearningCoach(), history, audio, visible => active = visible);
        try
        {
            window.StartAsync(default).GetAwaiter().GetResult();
            var input = Visible<TextBox>(window).Single(t => t.Name == "WritingAnswer");
            input.Text = "I study.";
            input.CaretIndex = 3;
            Press(window, "Slow");
            Assert.AreEqual(2, audio.Clicks);
            Assert.IsTrue(input.IsFocused);
            Assert.AreEqual(3, input.CaretIndex);
            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Assert.IsFalse(active);
            window.StartAsync(default).GetAwaiter().GetResult();
            Assert.IsTrue(active);
            Assert.AreEqual("I study.", input.Text);
            Assert.AreEqual(3, input.CaretIndex);
            Assert.AreEqual(2, audio.Clicks);
        }
        finally { window.Stop(); window.Close(); }
    }

    [TestMethod]
    [DataRow(WritingPracticeMode.Translate)]
    [DataRow(WritingPracticeMode.Dictation)]
    [DataRow(WritingPracticeMode.Paraphrase)]
    [DataRow(WritingPracticeMode.Combine)]
    [DataRow(WritingPracticeMode.Reverse)]
    public void Writing_EnterChecksOnceThenAdvances(WritingPracticeMode mode)
    {
        var controller = new MacAppController(AppSettings.Default with { WritingPracticeMode = mode, WritingRetypeEnabled = false }, _ => {});
        var history = WritingHistoryBook.InMemory();
        using var page = new WritingPracticeView(controller, new LearningCoach(), history);
        var window = new Window { Content = page, Width = 780, Height = 650 };
        window.Show();
        void Enter()
        {
            window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
        }
        try
        {
            Press(page, "Generate sentence");
            var input = Visible<TextBox>(page).Single(t => t.Name == "WritingAnswer");
            input.Text = mode == WritingPracticeMode.Reverse ? "Tôi học." : "I study.";
            Enter();
            Assert.AreEqual(1, history.Current.Checks.Count);
            Assert.AreEqual(mode, history.Current.Checks.Single().Mode);
            Enter();
            Assert.AreEqual(1, history.Current.Checks.Count);
            Assert.IsTrue(string.IsNullOrEmpty(input.Text));
        }
        finally { window.Close(); }
    }

    [TestMethod]
    public void Writing_ShowsOptionalSuggestionsApartFromMistakes()
    {
        var controller = new MacAppController(AppSettings.Default with { WritingRetypeEnabled = false }, _ => {});
        var history = WritingHistoryBook.InMemory();
        var check = new TaskCompletionSource<WritingFeedback>();
        check.SetResult(new WritingFeedback(100, WritingVerdict.Correct, "I study.", null, "Good", [])
        {
            Suggestions = [new WritingIssue(WritingIssueType.Vocabulary, "study", "learn", "Both are correct.")]
        });
        using var page = new WritingPracticeView(controller, new LearningCoach { PendingCheck = check }, history);
        var window = new Window { Content = page, Width = 780, Height = 650 };
        window.Show();
        try
        {
            Press(page, "Generate sentence");
            Visible<TextBox>(page).Single(t => t.Name == "WritingAnswer").Text = "I study.";
            Press(page, "Check");
            Dispatcher.UIThread.RunJobs();

            var texts = Visible<TextBlock>(page).Select(t => t.Text).ToList();
            CollectionAssert.Contains(texts, "No mistakes found. Well done!");
            CollectionAssert.Contains(texts, "Suggestions (optional)");
            CollectionAssert.Contains(texts, "Both are correct.");
            Assert.AreEqual(0, history.Current.Mistakes.Count);
        }
        finally { window.Close(); }
    }

    [TestMethod]
    public void Roadmap_PteStageStartsAtZeroPercent()
    {
        var controller = new MacAppController(AppSettings.Default, _ => {});
        var history = WritingHistoryBook.InMemory();
        history.ChooseRoadmapStage("paragraphs-pte");
        using var roadmap = new RoadmapSettingsPage(controller, _ => {}, history);
        var window = new Window { Content = roadmap, Width = 780, Height = 650 };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            var texts = Visible<TextBlock>(roadmap).Select(t => t.Text ?? "").ToList();
            Assert.AreEqual(WritingRoadmap.All.Count, texts.Count(t => t == "0% done"));
            Assert.IsFalse(texts.Any(t => t.Contains("Lessons + quick check")));
        }
        finally { window.Close(); }
    }

    [TestMethod]
    public void Roadmap_BannerFollowsPagesAndEndsSkippedDrill()
    {
        var controller = new MacAppController(AppSettings.Default, _ => {});
        var history = WritingHistoryBook.InMemory();
        var coach = new LearningCoach();
        using var grammar = new GrammarSettingsPage(controller, GrammarLessonLibrary.InMemory(coach), history);
        using var writing = new WritingPracticeView(controller, coach, history);
        SettingsWindow? host = null;
        using var roadmap = new RoadmapSettingsPage(controller, id => host!.SelectPage(id), history, grammar, writing: writing);
        host = new SettingsWindow(controller, new NoopPhraser(), new MacKeychainApiKeyStore(),
            new MacLoginItemRegistration(), _ => {}, () => {}, roadmapPage: roadmap, grammarPage: grammar, writingPage: writing)
            { Width = 820, Height = 560 };
        host.SelectPage(SettingsPageId.Roadmap);
        host.Show();
        try
        {
            Press(roadmap, RoadmapPresentation.StartButtonText(history.TodayPlan()));
            Assert.AreEqual(SettingsPageId.Grammar, host.CurrentPageId);
            Visible<RadioButton>(grammar).First().IsChecked = true;
            Press(grammar, "Check");
            Press(grammar, "Finish");
            Assert.IsFalse(history.Current.Quizzes.Single().IsPass);
            Assert.IsFalse(Visible<TextBlock>(host).Any(t => t.Text?.Contains("done ✓") == true));
            Press(host, "Next step →");
            Assert.AreEqual(SettingsPageId.Writing, host.CurrentPageId);
            var input = Visible<TextBox>(writing).Single(t => t.Name == "WritingAnswer");
            input.Text = "my draft";
            Press(host, "Lesson");
            Assert.AreEqual(SettingsPageId.Grammar, host.CurrentPageId);
            var banner = Visible<Border>(host).Single(b => b.Name == "SessionBanner");
            Press(banner, "Roadmap");
            Press(roadmap, "Resume");
            Assert.AreEqual("my draft", input.Text);
            Press(host, "End");
            Assert.AreEqual(SettingsPageId.Roadmap, host.CurrentPageId);
            Assert.IsFalse(Visible<Border>(host).Any(b => b.Name == "SessionBanner"));
            Assert.AreEqual(0, history.Current.Drills.Count);
            Press(roadmap, "Close");
            Press(roadmap, RoadmapPresentation.PracticeLabel(history.CurrentRoadmapStage().Practices.First()));
            Assert.IsTrue(Visible<TextBlock>(writing).Any(t => t.Text?.Contains($"sentence 1 of {RoadmapRules.ApplySentences}") == true));
        }
        finally { host.AllowClose(); host.Close(); }
    }

    [TestMethod]
    public void Roadmap_ChooseStageFollowProgressAndFinishGrammarDrill()
    {
        var controller = new MacAppController(AppSettings.Default, _ => {});
        var history = WritingHistoryBook.InMemory();
        var coach = new LearningCoach();
        using var grammar = new GrammarSettingsPage(controller, GrammarLessonLibrary.InMemory(coach), history);
        var window = new Window { Width = 540, Height = 400 };
        using var writing = new WritingPracticeView(controller, coach, history);
        RoadmapSettingsPage? page = null;
        using var roadmap = new RoadmapSettingsPage(controller, id => window.Content = id == SettingsPageId.Grammar ? grammar : id == SettingsPageId.Writing ? writing : page,
            history, grammar, writing: writing);
        page = roadmap;
        window.Content = page;
        window.Show();
        try
        {
            Press(page, "Set as my stage");
            Assert.AreEqual(2, history.CurrentRoadmapStage().Number);
            Press(page, "Follow my progress");
            Assert.AreEqual(1, history.CurrentRoadmapStage().Number);
            Press(page, RoadmapPresentation.StartButtonText(history.TodayPlan()));
            Assert.AreSame(grammar, window.Content);
            Assert.AreEqual("present-simple", coach.LastTopic);
            Visible<RadioButton>(grammar).Last().IsChecked = true;
            Press(grammar, "Check");
            Press(grammar, "Finish");
            Assert.AreEqual(1, history.Current.Quizzes.Count);
            Assert.AreEqual(1, history.RoadmapProgress(history.CurrentRoadmapStage()).LessonsDone);
            Press(grammar, GrammarPresentation.PracticeButtonText(controller.Settings.WritingExplanationLanguage));
            Assert.AreSame(writing, window.Content);
            for (int i = 0; i < 5; i++)
            {
                Visible<TextBox>(writing).Single(t => t.Name == "WritingAnswer").Text = "I study.";
                Press(writing, "Check");
                if (i < 4) Press(writing, "Next sentence");
            }
            Press(writing, "Practice again");
            Assert.IsTrue(Visible<Button>(writing).Any(b => Equals(b.Content, "Check")));
            Press(writing, "End practice");
            Assert.AreEqual(5, history.Current.Drills.Single().Passed);
            Assert.AreEqual(5, history.Current.Checks.Count);
        }
        finally { window.Close(); }
    }

    [TestMethod]
    public void Grammar_SearchInVietnameseBackAndReopenCachedLesson()
    {
        var controller = new MacAppController(AppSettings.Default, _ => {});
        var tutor = new LearningCoach();
        using var page = new GrammarSettingsPage(controller, GrammarLessonLibrary.InMemory(tutor));
        var window = new Window { Content = page };
        window.Show();
        try
        {
            Visible<TextBox>(page).Single().Text = "thì hiện tại đơn";
            Press(page, "Learn");
            Assert.AreEqual("present-simple", tutor.LastTopic);
            Press(page, "← All topics");
            Press(page, "Learn");
            Assert.AreEqual(1, tutor.Lessons);
            Press(page, "Rewrite lesson");
            Assert.AreEqual(2, tutor.Lessons);
        }
        finally { window.Close(); }
    }

    [TestMethod]
    public void Grammar_ReopensForANewNativeLanguageOnlyFromASavedLesson()
    {
        var controller = new MacAppController(AppSettings.Default with { WritingExplanationLanguage = WritingExplanationLanguage.Native }, _ => {});
        var tutor = new LearningCoach();
        using var page = new GrammarSettingsPage(controller, GrammarLessonLibrary.InMemory(tutor));
        var window = new Window { Content = page };
        window.Show();
        bool Shows(string text) => Visible<TextBlock>(page).Any(t => t.Text == text);
        void Reattach(string native)
        {
            window.Content = null;
            controller.Update(controller.Settings with { NativeLanguage = native });
            window.Content = page;
            Dispatcher.UIThread.RunJobs();
        }
        try
        {
            var topic = GrammarTopics.Find("present-simple")!;
            page.OpenTopicAsync(topic).GetAwaiter().GetResult();
            Assert.IsTrue(Shows("Bản chất"));
            Assert.IsTrue(Shows(GrammarPresentation.TopicTitle(topic)));

            Reattach("ko");
            Assert.AreEqual(1, tutor.Lessons, "changing the setting never writes a lesson");
            Assert.IsTrue(Shows("Bản chất"), "the open lesson stays");
            Assert.IsTrue(Shows(topic.Name), "the title follows the setting");

            Press(page, "Rewrite lesson");
            Assert.AreEqual(2, tutor.Lessons);
            Assert.IsTrue(Shows("The core idea"));

            Reattach("vi");
            Assert.AreEqual(2, tutor.Lessons);
            Assert.IsTrue(Shows("Bản chất"));

            Reattach("ko");
            Press(page, "← All topics");
            Assert.AreEqual("e.g. passive voice, used to…", Visible<TextBox>(page).Single().PlaceholderText);
            Assert.IsTrue(Shows("Tenses"));
        }
        finally { window.Close(); }
    }

    [TestMethod]
    public void Grammar_LanguageChangeWhileALessonLoads()
    {
        var controller = new MacAppController(AppSettings.Default with { WritingExplanationLanguage = WritingExplanationLanguage.Native }, _ => {});
        var tutor = new LearningCoach();
        var library = GrammarLessonLibrary.InMemory(tutor);
        var topic = GrammarTopics.Find("present-simple")!;
        using var page = new GrammarSettingsPage(controller, library);
        var window = new Window { Content = page };
        window.Show();
        bool Shows(string text) => Visible<TextBlock>(page).Any(t => t.Text == text);
        Button Rewrite() => Visible<Button>(page).Single(b => Equals(b.Content, "Rewrite lesson"));
        void Reattach(string native)
        {
            window.Content = null;
            controller.Update(controller.Settings with { NativeLanguage = native });
            window.Content = page;
            Dispatcher.UIThread.RunJobs();
        }
        GrammarLesson Late() => new(topic.Key, topic.Name, WritingExplanationLanguage.Native, "Late", [], [], [], "", [],
            [new("I study.", "Tôi học.")], [], DateTimeOffset.UtcNow);
        try
        {
            // Nothing is saved for Korean: the pending lesson keeps loading and is shown when it arrives.
            var pending = tutor.PendingLesson = new();
            _ = page.OpenTopicAsync(topic);
            Assert.IsFalse(Rewrite().IsEffectivelyEnabled, "no second request while one is loading");
            Reattach("ko");
            Assert.IsTrue(Shows(GrammarPresentation.LoadingText));
            Assert.IsTrue(Shows(topic.Name));
            Assert.IsFalse(Rewrite().IsEffectivelyEnabled);
            Assert.AreEqual(1, tutor.Lessons);
            pending.SetResult(Late());
            Assert.IsTrue(Shows("Late"));
            Assert.IsTrue(Rewrite().IsEffectivelyEnabled);
            Assert.IsNotNull(library.Cached(topic, WritingExplanationLanguage.Native, "vi"));

            // A saved lesson for the new language opens at once; the late one is kept but not shown.
            tutor.PendingLesson = null;
            Press(page, "Rewrite lesson");
            Assert.IsTrue(Shows("Habits"));
            pending = tutor.PendingLesson = new();
            Reattach("vi");
            _ = page.OpenTopicAsync(topic, true);
            Reattach("ko");
            Assert.IsTrue(Shows("Habits"));
            Assert.IsTrue(Rewrite().IsEffectivelyEnabled);
            pending.SetResult(Late() with { Essence = "Too late" });
            Assert.IsFalse(Shows("Too late"));
            Assert.AreEqual("Too late", library.Cached(topic, WritingExplanationLanguage.Native, "vi")!.Essence);
            Assert.AreEqual(3, tutor.Lessons);
        }
        finally { window.Close(); }
    }

    [TestMethod]
    public void PteWriting_AnswerHistoryFilterRewriteAndDeleteConfirmation()
    {
        var controller = new MacAppController(AppSettings.Default, _ => {});
        var library = PteWritingLibrary.InMemory();
        using var page = new PteWritingSettingsPage(controller, new LearningCoach(), library, WritingHistoryBook.InMemory());
        var window = new Window { Content = page, Width = 540, Height = 430 };
        window.Show();
        try
        {
            page.SelectLevel(WritingLevel.Medium);
            Press(page, "New situation");
            Assert.AreEqual(WritingLevel.Medium, library.Current.Tasks.Single().Level);
            Visible<TextBox>(page).Single().Text = "I study.";
            Press(page, "Check");
            Assert.AreEqual(1, library.Current.Tasks.Single().Attempts.Count);
            Press(page, "History");
            var filter = Visible<ComboBox>(page).Single();
            filter.SelectedIndex = 3;
            Assert.IsTrue(Visible<TextBlock>(page).Any(t => t.Text == "No matching situations."));
            filter.SelectedIndex = 0;
            Assert.IsTrue(Visible<Expander>(page).Any());
            Assert.IsTrue(Visible<TextBlock>(page).Any(t => t.Text?.Contains("Tip 0/3") == true && t.Text.Contains("latest")));
            Press(page, "Write again");
            Assert.IsTrue(string.IsNullOrEmpty(Visible<TextBox>(page).Single().Text));
            Assert.IsTrue(Visible<Expander>(page).Any(t => Equals(t.Header, "Previous attempt")));
            Press(page, "History");
            Press(page, "Delete");
            Assert.AreEqual(1, library.Current.Tasks.Count);
            Press(page, "Confirm delete");
            Assert.AreEqual(0, library.Current.Tasks.Count);
        }
        finally { window.Close(); }
    }

    [TestMethod]
    public void Display_DeckPenAndDelayAreStagedUntilSaved()
    {
        var controller = new MacAppController(AppSettings.Default, _ => {});
        var window = new SettingsWindow(controller, new NoopPhraser(), new MacKeychainApiKeyStore(),
            new MacLoginItemRegistration(), _ => {}, () => {});
        window.SelectPage(SettingsPageId.Display);
        window.Show();
        try
        {
            var delay = Visible<Slider>(window).Single(s => s.Maximum == 5);
            delay.Value = 5;
            Press(window, "Cancel");
            Assert.AreEqual((double)controller.Settings.PracticeAudioDelaySeconds, delay.Value);
            delay.Value = 4;
            Visible<CheckBox>(window).Single(b => Equals(b.Content, "Show floating flashcard")).IsChecked = true;
            Visible<RadioButton>(window).Single(b => Equals(b.Content, "Practice my list")).IsChecked = true;
            Assert.IsFalse(controller.Settings.ShowFloatingFlashcard);
            Press(window, "Save changes");
            Assert.IsTrue(controller.Settings.ShowFloatingFlashcard);
            Assert.AreEqual(4, controller.Settings.PracticeAudioDelaySeconds);
            Assert.AreEqual(FloatingPenAction.ListPractice, controller.Settings.PenAction);
        }
        finally { window.AllowClose(); window.Close(); }
    }

    [TestMethod]
    public void ProviderSelectionAndEmptySaveNeverReadOrDeleteKeys()
    {
        var keys = new TestKeys();
        var controller = new MacAppController(AppSettings.Default, _ => {});
        var page = new AiSettingsPage(controller, Enum.GetValues<AiProvider>().ToDictionary(p => p, p => new MacKeychainApiKeyStore(keys)));
        var window = new Window { Content = page };
        window.Show();
        try
        {
            Visible<RadioButton>(page).Single(r => Equals(r.Content, "Groq (free, fast)")).IsChecked = true;
            Assert.AreEqual(AiProvider.Groq, controller.Settings.AiProvider);
            Press(page, "Save key");
            Assert.AreEqual(0, keys.Calls);
            Visible<TextBox>(page).First().Text = "test-only";
            Press(page, "Save key");
            Assert.AreEqual(1, keys.Calls);
            Assert.IsTrue(AiProviderRules.IsKeyConfigured(controller.Settings, AiProvider.Gemini));
            Press(page, "Clear key");
            Assert.AreEqual(2, keys.Calls);
            Assert.IsFalse(AiProviderRules.IsKeyConfigured(controller.Settings, AiProvider.Gemini));
        }
        finally { window.Close(); }
    }

    private sealed class TestKeys : IMacKeychainAccess
    {
        public int Calls;
        public int Read(out byte[]? data) { Calls++; data = null; return -25300; }
        public int Write(byte[] data) { Calls++; return 0; }
        public int Delete() { Calls++; return 0; }
    }

    private sealed class LearningCoach : IGrammarTutor, IWritingCoach, IPteWritingCoach
    {
        public string? LastTopic;
        public int Lessons;
        public TaskCompletionSource<GrammarLesson>? PendingLesson;
        public Task<GrammarLesson> CreateLessonAsync(GrammarTopic topic, WritingExplanationLanguage language, CancellationToken cancellationToken = default,
            string nativeLanguage = "vi")
        {
            Lessons++;
            LastTopic = topic.Key;
            if (PendingLesson != null) return PendingLesson.Task;
            return Task.FromResult(new GrammarLesson(topic.Key, topic.Name, language, "Habits", [], [], [], "", [],
                [new("I study.", "Tôi học.")], [new("I ___.", ["studies", "study"], 1, "Base form.")], DateTimeOffset.UtcNow) { NativeLanguage = nativeLanguage });
        }
        public TaskCompletionSource<WritingPrompt>? PendingPrompt { get; init; }
        public Task<WritingPrompt> GenerateAsync(WritingRequest request, CancellationToken cancellationToken = default) =>
            PendingPrompt?.Task ?? Task.FromResult(new WritingPrompt("Tôi học.", "I study.", "Study", request.Level, WritingTips.Empty) { Mode = request.Mode, SourceEnglish = request.Mode == WritingPracticeMode.Combine ? "I read.\nI learn." : "I learn." });
        public TaskCompletionSource<WritingFeedback>? PendingCheck { get; init; }
        public Task<WritingFeedback> CheckAsync(WritingPrompt prompt, string translation, WritingExplanationLanguage language, CancellationToken cancellationToken = default) =>
            PendingCheck?.Task ?? Task.FromResult(new WritingFeedback(100, WritingVerdict.Correct, translation, null, "Good", []));
        public Task<PteTask> GenerateAsync(PteGenerateRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new PteTask { Id = Guid.NewGuid(), CreatedAt = DateTimeOffset.UtcNow, Level = request.Level,
                TopicKey = request.Topic.Key, TopicName = request.Topic.Name, Title = "Study", Situation = "Describe a habit." });
        public Task<PteReview> ReviewAsync(PteTask task, string text, WritingExplanationLanguage language, CancellationToken cancellationToken = default,
            string nativeLanguage = MeaningLanguages.Vietnamese) =>
            Task.FromResult(new PteReview { OverallComment = "Good", SentenceReviews = [new(text, text)] });
    }
}
