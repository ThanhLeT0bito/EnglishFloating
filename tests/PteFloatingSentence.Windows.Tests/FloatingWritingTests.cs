using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;
using ValidationResult = PteFloatingSentence.Core.ValidationResult;

namespace PteFloatingSentence.Windows.Tests;

[TestClass]
[DoNotParallelize]
public sealed class FloatingWritingTests
{
    private static readonly WritingPrompt Prompt = new(
        "Sáng nay đường bị kẹt xe nên tôi đến công ty muộn.",
        "There was a traffic jam this morning, so I got to the office late.",
        "Traffic & transport",
        WritingLevel.Medium,
        new WritingTips([new("kẹt xe", "traffic jam", "noun")], "Use the past simple.", "There was"));

    private static readonly WritingFeedback Feedback = new(
        72,
        WritingVerdict.Almost,
        "There was a traffic jam this morning, so I got to the office late.",
        null,
        "Good try.",
        [new(WritingIssueType.Grammar, "was traffic jam", "there was a traffic jam", "Needs a subject.")]);

    [TestMethod]
    public void Panel_ActivateGeneratesFirstSentenceAndFoldsTopics()
    {
        RunOnSta(() =>
        {
            var (panel, coach) = CreatePanel(WritingTopicRules.ToggleSelection(AppSettings.Default, "traffic"));

            panel.ActivateAsync(WritingTopicRules.ToggleSelection(AppSettings.Default, "traffic")).GetAwaiter().GetResult();

            Assert.AreEqual(Prompt.Vietnamese, Text(panel, "VietnameseText"));
            CollectionAssert.AreEqual(new[] { "Traffic & transport" }, coach.Requests[0].TopicNames.ToArray());
            Assert.IsTrue(panel.IsTopicsCollapsed);
            StringAssert.Contains(Text(panel, "TopicsSummaryText"), "Traffic & transport");
            Assert.AreEqual(Visibility.Collapsed, ((FrameworkElement)panel.FindName("ResultToggleButton")).Visibility);
        });
    }

    [TestMethod]
    public void FloatingWindow_UsesTheNewLanguageAndKeepsTheOpenExercise()
    {
        RunOnSta(() =>
        {
            var coach = new FakeCoach();
            var settings = AppSettings.Default with { WritingPracticeMode = WritingPracticeMode.Reverse };
            var window = new FloatingWindow(new NoopPlayer(), null, null) { WritingCoach = coach };
            window.ApplySettings(settings);
            var pen = (Button)window.FindName("WritingButton");
            Assert.AreEqual("Writing practice: translate Vietnamese into English", pen.ToolTip);
            window.StartWriting();
            var panel = (FloatingWritingPanel)window.FindName("WritingPanel");
            var answer = (TextBox)panel.FindName("AnswerInput");
            answer.Text = "Câu trả lời";
            var asked = coach.Requests.Count;

            window.ApplySettings(settings with { NativeLanguage = "ko" });
            Assert.AreEqual("Writing practice: translate Korean into English", pen.ToolTip);
            Assert.AreEqual("한국어", ((RadioButton)panel.FindName("VietnameseExplanationButton")).Content);
            Assert.AreEqual("EN → KO", ((RadioButton)panel.FindName("ReverseModeButton")).Content);
            Assert.AreEqual("Translate the Korean sentence into English", ((RadioButton)panel.FindName("TranslateModeButton")).ToolTip);
            StringAssert.Contains(Text(panel, "TopicsSummaryText"), "EN → KO");
            Assert.AreEqual(asked, coach.Requests.Count, "Changing the language must not start a request.");
            Assert.AreEqual("Câu trả lời", answer.Text);
            StringAssert.Contains(Text(panel, "AnswerPlaceholder"), "Vietnamese");

            Click(panel, "CheckButton");
            Assert.AreEqual("vi", coach.LastCheckLanguage);
            Click(panel, "NextButton");
            Assert.AreEqual("ko", coach.Requests[^1].NativeLanguage);
            StringAssert.Contains(Text(panel, "AnswerPlaceholder"), "Korean");
            window.Close();
        });
    }

    [TestMethod]
    public void Panel_TopicsArrowTogglesAndChangesRaisePreferences()
    {
        RunOnSta(() =>
        {
            var (panel, _) = CreatePanel();
            AppSettings? changed = null;
            panel.PreferencesChanged += settings => changed = settings;

            Click(panel, "TopicsToggleButton");
            Assert.IsFalse(panel.IsTopicsCollapsed);
            var chip = ((Panel)panel.FindName("TopicPanel")).Children.OfType<ToggleButton>().Single(c => (string)c.Tag == "it-work");
            chip.IsChecked = true;
            chip.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            ((RadioButton)panel.FindName("HardLevelButton")).IsChecked = true;

            Assert.IsNotNull(changed);
            CollectionAssert.AreEqual(new[] { "it-work" }, changed!.SelectedWritingTopicKeys.ToArray());
            Assert.AreEqual(WritingLevel.Hard, changed.WritingLevel);
            StringAssert.Contains(Text(panel, "TopicsSummaryText"), "Hard");

            Click(panel, "TopicsToggleButton");
            Assert.IsTrue(panel.IsTopicsCollapsed);
        });
    }

    [TestMethod]
    public void Panel_CheckShowsResultSectionThatCanBeHidden()
    {
        RunOnSta(() =>
        {
            var (panel, coach) = CreatePanel();
            panel.ActivateAsync(AppSettings.Default).GetAwaiter().GetResult();
            ((TextBox)panel.FindName("AnswerInput")).Text = "This morning road was traffic jam.";

            Click(panel, "CheckButton");

            Assert.AreEqual("This morning road was traffic jam.", coach.LastAnswer);
            Assert.AreEqual(Visibility.Visible, ((FrameworkElement)panel.FindName("ResultToggleButton")).Visibility);
            Assert.IsFalse(panel.IsResultCollapsed);
            StringAssert.Contains(Text(panel, "ResultSummaryText"), "72 · Almost there");
            Assert.AreEqual(Feedback.CorrectedSentence, Text(panel, "CorrectedText"));
            Assert.AreEqual(1, ((Panel)panel.FindName("IssuesPanel")).Children.Count);

            Click(panel, "ResultToggleButton");
            Assert.IsTrue(panel.IsResultCollapsed);
            Click(panel, "CheckButton");
            Assert.IsTrue(panel.IsResultCollapsed, "a hidden result stays hidden on the next check");
        });
    }

    [TestMethod]
    public void Panel_TipSaveAndAudioUseHostCallbacks()
    {
        RunOnSta(() =>
        {
            var (panel, _) = CreatePanel();
            string? saved = null;
            string? played = null;
            panel.SaveSentence = text => { saved = text; return new ValidationResult(true, null); };
            panel.AudioRequested += request => played = request.Text;
            panel.ActivateAsync(AppSettings.Default).GetAwaiter().GetResult();

            Click(panel, "TipButton");
            Assert.AreEqual(Visibility.Visible, ((FrameworkElement)panel.FindName("TipsPanel")).Visibility);
            Assert.AreEqual("1/3", Text(panel, "TipButtonText"));

            ((TextBox)panel.FindName("AnswerInput")).Text = "There was traffic jam.";
            Click(panel, "CheckButton");
            Click(panel, "SaveToListButton");
            Click(panel, "AudioButton");

            Assert.AreEqual(Feedback.CorrectedSentence, saved);
            Assert.AreEqual(Feedback.CorrectedSentence, played);
            Assert.AreEqual("Saved to your active study list.", Text(panel, "SaveStatusText"));
        });
    }

    [TestMethod]
    public void FloatingWindow_PenOpensWritingOrListPracticeAsConfigured()
    {
        RunOnSta(() =>
        {
            var listId = Guid.NewGuid();
            var settings = AppSettings.Default with
            {
                ActiveListId = listId,
                StudyLists = [new StudyList(listId, "List", 0, [new StudySentence(Guid.NewGuid(), "There was a lot of traffic this morning.")])]
            };
            var window = new FloatingWindow(new NoopPlayer(), null, null) { WritingCoach = new FakeCoach() };
            var pen = (Button)window.FindName("WritingButton");

            window.ApplySettings(settings);
            pen.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Assert.IsTrue(window.IsWritingMode);
            window.ExitWriting();

            window.ApplySettings(settings with { PenAction = FloatingPenAction.ListPractice });
            StringAssert.Contains((string)pen.ToolTip, "Practice this list");
            pen.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Assert.IsTrue(window.IsPracticeMode);
            Assert.IsFalse(window.IsWritingMode);
            window.Close();
        });
    }

    [TestMethod]
    public void FloatingWindow_PracticeHidesTheAnswerUntilTheEyeIsClicked()
    {
        RunOnSta(() =>
        {
            var sentence = new StudySentence(Guid.NewGuid(), "You must wear a hard hat on the construction site");
            var list = new StudyList(Guid.NewGuid(), "List", 0, [sentence]);
            var window = new FloatingWindow(new NoopPlayer(), null, null);
            window.ApplySettings(AppSettings.Default with { StudyLists = [list], ActiveListId = list.Id });
            window.StartPractice();

            var panel = (System.Windows.Controls.WrapPanel)window.FindName("PracticeProjectionPanel");
            var label = (TextBlock)window.FindName("PracticeFeedbackLabel");
            var eye = (Button)window.FindName("PracticeRevealButton");
            var box = panel.Children.OfType<TextBox>().First();
            var projection = ReviewPracticeRules.CreateProjection(sentence);
            var answer = projection.Tokens[projection.HiddenTokenIndexes[0]].SourceText;

            window.SubmitPracticeAnswer(box, "wrongword");
            Assert.AreEqual("Try again.", label.Text);
            Assert.AreEqual(Visibility.Visible, eye.Visibility);

            eye.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            StringAssert.Contains(label.Text, answer);
            Assert.IsTrue(window.IsPracticeAnswerShown);

            window.SubmitPracticeAnswer(box, "stillwrong");
            StringAssert.Contains(label.Text, answer, "another wrong try keeps the answer shown");

            window.TogglePracticeAnswer();
            Assert.AreEqual("Try again.", label.Text);

            window.SubmitPracticeAnswer(box, answer.Trim('.', ',', '!', '?'));
            Assert.AreEqual(Visibility.Collapsed, label.Visibility);
            Assert.AreEqual(Visibility.Collapsed, eye.Visibility);
            window.Close();
        });
    }

    [TestMethod]
    public void FloatingWindow_ExitWritingShowsTheVocabularyCardsAgain()
    {
        RunOnSta(() =>
        {
            var listId = Guid.NewGuid();
            var item = new VocabularyItem(Guid.NewGuid(), "commute", "commute", Meaning: "Đi làm hằng ngày.", Status: VocabularyStatus.Ready);
            var settings = AppSettings.Default with
            {
                ShowVocabularyCards = true,
                ActiveListId = listId,
                StudyLists = [new StudyList(listId, "List", 0, [new StudySentence(Guid.NewGuid(), "My commute is long.", Vocabulary: [item])])]
            };
            var window = new FloatingWindow(new NoopPlayer(), null, null) { WritingCoach = new FakeCoach() };
            window.ApplySettings(settings);
            var cards = (FrameworkElement)window.FindName("VocabularyPanel");
            Assert.AreEqual(Visibility.Visible, cards.Visibility);

            window.StartWriting();
            Assert.AreEqual(Visibility.Collapsed, cards.Visibility);

            window.ExitWriting();
            Assert.AreEqual(Visibility.Visible, cards.Visibility, "the same sentence's cards come back");
            window.Close();
        });
    }

    [TestMethod]
    public void FloatingWindow_StartAndExitWriting()
    {
        RunOnSta(() =>
        {
            var window = new FloatingWindow(new NoopPlayer(), null, null) { WritingCoach = new FakeCoach() };
            window.ApplySettings(AppSettings.Default);
            var panel = (FrameworkElement)window.FindName("WritingPanel");
            var normal = (FrameworkElement)window.FindName("NormalSentenceContainer");

            window.StartWriting();
            Assert.IsTrue(window.IsWritingMode);
            Assert.AreEqual(Visibility.Visible, panel.Visibility);
            Assert.AreEqual(Visibility.Collapsed, normal.Visibility);
            Assert.AreEqual("Exit Writing", ((MenuItem)window.FindName("WritingMenuItem")).Header);

            window.ApplySettings(AppSettings.Default with { FontSize = 40 });
            Assert.AreEqual(Visibility.Visible, panel.Visibility, "settings updates keep writing on screen");

            window.StartPractice();
            Assert.IsFalse(window.IsWritingMode, "practice replaces writing");
            Assert.AreEqual(Visibility.Collapsed, panel.Visibility);

            window.ExitPractice();
            window.StartWriting();
            window.ExitWriting();
            Assert.AreEqual(Visibility.Visible, normal.Visibility);
            Assert.AreEqual("Start Writing", ((MenuItem)window.FindName("WritingMenuItem")).Header);
            window.Close();
        });
    }

    [TestMethod]
    public void FloatingWindow_ForwardsWritingPreferences()
    {
        RunOnSta(() =>
        {
            var window = new FloatingWindow(new NoopPlayer(), null, null) { WritingCoach = new FakeCoach() };
            window.ApplySettings(AppSettings.Default);
            AppSettings? forwarded = null;
            window.WritingPreferencesChanged += (_, settings) => forwarded = settings;
            window.StartWriting();
            var panel = (FloatingWritingPanel)window.FindName("WritingPanel");

            ((RadioButton)panel.FindName("EasyLevelButton")).IsChecked = true;

            Assert.AreEqual(WritingLevel.Easy, forwarded!.WritingLevel);
            window.Close();
        });
    }

    private static (FloatingWritingPanel Panel, FakeCoach Coach) CreatePanel(AppSettings? settings = null)
    {
        var coach = new FakeCoach();
        var panel = new FloatingWritingPanel();
        panel.SetCoach(coach);
        panel.UpdateSettings(settings ?? AppSettings.Default);
        return (panel, coach);
    }

    private static string Text(FrameworkElement root, string name) => ((TextBlock)root.FindName(name)).Text;

    private static void Click(FrameworkElement root, string name) =>
        ((ButtonBase)root.FindName(name)).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    [TestMethod]
    public void ThirtyWordSentence_WrapsInTheFloatingCardAtTheDefaultSize()
    {
        RunOnSta(() =>
        {
            const string sentence = "Although the university library closes earlier during the summer holidays, students who are preparing for their final examinations can still reserve a quiet study room by completing the online form.";
            var list = new StudyList(Guid.NewGuid(), "Day 1", 0, [new StudySentence(Guid.NewGuid(), sentence)]);
            var window = new FloatingWindow(new NoopPlayer(), null, null);
            try
            {
                window.ApplySettings(AppSettings.Default with { ActiveListId = list.Id, StudyLists = [list] });
                window.Show();
                window.UpdateLayout();

                var box = (RichTextBox)window.FindName("SentenceBox");
                var shown = new System.Windows.Documents.TextRange(box.Document.ContentStart, box.Document.ContentEnd).Text.TrimEnd();
                Assert.AreEqual(sentence, shown);
                var first = box.Document.ContentStart.GetCharacterRect(System.Windows.Documents.LogicalDirection.Forward);
                var last = box.Document.ContentEnd.GetCharacterRect(System.Windows.Documents.LogicalDirection.Backward);
                Assert.IsTrue(last.Top >= first.Bottom - 1, "The sentence should wrap onto more lines.");
                Assert.IsTrue(last.Bottom <= box.ActualHeight + 1, $"Last line is clipped: {last.Bottom} > {box.ActualHeight}");
                Assert.IsTrue(window.ActualWidth <= 1040, $"Unexpected width {window.ActualWidth}");
            }
            finally { window.Close(); }
        });
    }

    private static void RunOnSta(Action action)
    {
        Exception? exception = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (exception is not null)
            ExceptionDispatchInfo.Capture(exception).Throw();
    }

    private sealed class FakeCoach : IWritingCoach
    {
        public List<WritingRequest> Requests { get; } = [];
        public string? LastAnswer { get; private set; }
        public string? LastCheckLanguage { get; private set; }

        public Task<WritingPrompt> GenerateAsync(WritingRequest request, CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return Task.FromResult(Prompt with { Mode = request.Mode, NativeLanguage = request.NativeLanguage });
        }

        public Task<WritingFeedback> CheckAsync(WritingPrompt prompt, string translation, WritingExplanationLanguage language, CancellationToken cancellationToken = default)
        {
            LastAnswer = translation;
            LastCheckLanguage = prompt.NativeLanguage;
            return Task.FromResult(Feedback);
        }
    }

    private sealed class NoopPlayer : IAudioPlayer
    {
        public bool IsPlaying { get; private set; }

        public Task PlayFileAsync(string filePath, Action onEnded, Action<Exception> onError)
        {
            IsPlaying = true;
            return Task.CompletedTask;
        }

        public void Stop() => IsPlaying = false;

        public void Dispose()
        {
        }
    }
}
