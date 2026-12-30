using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows.Tests;

/// <summary>Follows one change of "My language" from the Display page to every page that uses it.</summary>
[TestClass, DoNotParallelize] // WPF cannot load XAML on several threads at once
public sealed class NativeLanguagePickerTests
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static readonly CustomFlashcardDeck Deck = new(Guid.NewGuid(), "Words",
        [new CustomVocabularyCard(Guid.NewGuid(), "apply", "apply", null, "To ask for a job.", "I apply today.")]);

    private static readonly AppSettings App = AppSettings.Default with
    {
        WritingPracticeMode = WritingPracticeMode.Reverse,
        WritingExplanationLanguage = WritingExplanationLanguage.Native,
        WritingRetypeEnabled = false,
        WritingAutoPlayCorrected = false,
        FlashcardMeaningLanguage = "vi",
        CustomFlashcardDecks = [Deck],
        ActiveFlashcardDeckKey = FlashcardRules.CustomDeckKey(Deck.Id)
    };

    [TestMethod]
    public void ChoosingALanguage_ReachesEveryPageBeforeSave_AndCancelDropsIt() => RunOnSta(() =>
    {
        var ai = new RecordingAi();
        AppSettings? saved = null;
        var window = Open(App, ai, settings => saved = settings);
        var writing = Page<WritingPage>(window, SettingsPageId.Writing, "WritingPageControl");
        var pte = Page<PteWritingPage>(window, SettingsPageId.PteWriting, "PteWritingPageControl");
        var grammar = Page<GrammarPage>(window, SettingsPageId.Grammar, "GrammarPageControl");
        var flashcards = Page<FlashcardsPage>(window, SettingsPageId.Flashcards, "FlashcardsPageControl");
        var roadmap = Page<RoadmapPage>(window, SettingsPageId.Roadmap, "RoadmapPageControl");
        var transcript = Page<LiveTranscriptPage>(window, SettingsPageId.LiveTranscript, "LiveTranscriptPageControl");
        var conversation = Page<ConversationPage>(window, SettingsPageId.Conversation, "ConversationPageControl");
        try
        {
            Assert.IsTrue(StageTexts(roadmap).Any(text => text.StartsWith(WritingRoadmap.All[0].VietnameseTitle, StringComparison.Ordinal)));
            Wait(writing.GenerateAsync());
            Wait(pte.NewSituationAsync());
            Wait(grammar.OpenTopicAsync("present-simple"));
            CollectionAssert.AreEqual(new[] { "writing vi", "pte vi", "lesson vi" }, ai.Summary);
            var asked = ai.Calls.Count;
            ((TextBox)writing.FindName("AnswerBox")).Text = "Tôi đi làm";
            ((TextBox)pte.FindName("AnswerBox")).Text = "I went home.";

            Choose(window, "ko");

            // Nothing is asked and nothing typed is lost.
            Assert.AreEqual(asked, ai.Calls.Count);
            Assert.AreEqual("Tôi đi làm", ((TextBox)writing.FindName("AnswerBox")).Text);
            Assert.AreEqual("I went home.", ((TextBox)pte.FindName("AnswerBox")).Text);
            // The open exercises are still Vietnamese; the options describe the next one.
            Assert.AreEqual("Translate into Vietnamese", Text(writing, "PromptHeaderText"));
            Assert.AreEqual("Vietnamese translation", ((Expander)pte.FindName("TranslationExpander")).Header);
            Assert.AreEqual("EN → KO", ((RadioButton)writing.FindName("ReverseModeButton")).Content);
            Assert.AreEqual("한국어", ((RadioButton)writing.FindName("VietnameseExplanationButton")).Content);
            Assert.AreEqual("Korean subtitles", ((CheckBox)transcript.FindName("VietnameseCheck")).Content);
            Assert.AreEqual("ko", transcript.NativeLanguage!());
            Assert.AreEqual("ko", conversation.NativeLanguage!());
            Assert.AreEqual(false, ((ComboBox)conversation.FindName("TopicCombo")).Tag);
            var meanings = (ComboBox)flashcards.FindName("MeaningLanguageCombo");
            CollectionAssert.AreEqual(new[] { "en", "ko" }, meanings.Items.Cast<MeaningLanguage>().Select(l => l.Code).ToArray());
            Assert.IsFalse(StageTexts(roadmap).Any(text => text.Contains(WritingRoadmap.All[0].VietnameseTitle, StringComparison.Ordinal)));
            Assert.IsTrue(StageTexts(roadmap).Contains(WritingRoadmap.All[0].Goal));
            Assert.IsTrue(Labels((DependencyObject)roadmap.FindName("StagesPanel")).Any(label => label.StartsWith("EN → KO", StringComparison.Ordinal)));
            Assert.IsFalse(Labels((DependencyObject)roadmap.FindName("StagesPanel")).Any(label => label.StartsWith("EN → VI", StringComparison.Ordinal)));

            ai.Calls.Clear();
            Wait(writing.CheckAsync());
            Wait(writing.GenerateAsync());
            ((TextBox)writing.FindName("AnswerBox")).Text = "나는 일하러 간다";
            Wait(writing.CheckAsync());
            pte.CheckCurrentText();
            Pump();
            Wait(pte.NewSituationAsync());
            Wait(grammar.OpenTopicAsync("articles"));
            Wait(flashcards.StartCheckAsync());
            Assert.AreEqual("writing check vi, writing ko, writing check ko, pte review ko, pte ko, lesson ko, meanings ko", string.Join(", ", ai.Summary));
            Assert.AreEqual("Translate into Korean", Text(writing, "PromptHeaderText"));
            Assert.AreEqual("Korean translation", ((Expander)pte.FindName("TranslationExpander")).Header);

            window.NavigateTo(SettingsPageId.Writing);
            Assert.AreEqual("Translate Korean sentences into English and get AI feedback", ((TextBlock)window.FindName("PageSubtitle")).Text);
        }
        finally
        {
            Click(window, "CancelButton_Click");
        }

        Assert.IsNull(saved, "Cancel must not save the choice.");
        // The app still has the old settings, so the reopened window and the floating window stay Vietnamese.
        AssertAppUses(App, "vi", "Tiếng Việt", "EN → VI");
    });

    [TestMethod]
    public void SavingTheLanguage_ReachesTheReopenedWindowAndTheFloatingWindow() => RunOnSta(() =>
    {
        AppSettings? saved = null;
        var window = Open(App, new RecordingAi(), settings => saved = settings);
        Choose(window, "ko");
        Click(window, "SaveButton_Click");

        var app = SettingsUpdateMerger.MergeEditableFields(App, saved!);
        Assert.AreEqual("ko", app.NativeLanguage);
        AssertAppUses(app, "ko", "한국어", "EN → KO");
    });

    [TestMethod]
    public void ClosingTheWindow_RemovesTheLanguageHandler() => RunOnSta(() =>
    {
        var window = Open(App, new RecordingAi(), _ => { });
        var display = Page<DisplayPage>(window, SettingsPageId.Display, "DisplayPageControl");
        var handlers = typeof(DisplayPage).GetField("NativeLanguageChanged", Hidden)!;
        Assert.AreEqual(1, ((Delegate)handlers.GetValue(display)!).GetInvocationList().Length);
        window.Close();
        Assert.IsNull(handlers.GetValue(display));
    });

    /// <summary>Opens Settings and the floating window from <paramref name="app"/> and checks what each AI call gets.</summary>
    private static void AssertAppUses(AppSettings app, string code, string nativeName, string reverse)
    {
        var ai = new RecordingAi();
        var window = Open(app, ai, _ => { });
        var floating = new FloatingWindow(new NoopPlayer(), null, null) { WritingCoach = ai };
        try
        {
            var writing = Page<WritingPage>(window, SettingsPageId.Writing, "WritingPageControl");
            Assert.AreEqual(nativeName, ((RadioButton)writing.FindName("VietnameseExplanationButton")).Content);
            Wait(writing.GenerateAsync());
            Wait(Page<PteWritingPage>(window, SettingsPageId.PteWriting, "PteWritingPageControl").NewSituationAsync());
            Wait(Page<GrammarPage>(window, SettingsPageId.Grammar, "GrammarPageControl").OpenTopicAsync("present-simple"));
            Assert.AreEqual(code, Page<LiveTranscriptPage>(window, SettingsPageId.LiveTranscript, "LiveTranscriptPageControl").NativeLanguage!());
            Assert.AreEqual(code, Page<ConversationPage>(window, SettingsPageId.Conversation, "ConversationPageControl").NativeLanguage!());
            var meanings = (ComboBox)Page<FlashcardsPage>(window, SettingsPageId.Flashcards, "FlashcardsPageControl").FindName("MeaningLanguageCombo");
            Assert.AreEqual(code, ((MeaningLanguage)meanings.Items[1]!).Code);
            Assert.AreEqual(code, Page<DisplayPage>(window, SettingsPageId.Display, "DisplayPageControl").NativeLanguage);

            floating.ApplySettings(app);
            floating.StartWriting();
            Pump();
            var panel = (FloatingWritingPanel)floating.FindName("WritingPanel");
            Assert.AreEqual(reverse, ((RadioButton)panel.FindName("ReverseModeButton")).Content);
            CollectionAssert.AreEqual(new[] { $"writing {code}", $"pte {code}", $"lesson {code}", $"writing {code}" }, ai.Summary);
        }
        finally
        {
            floating.Close();
            window.Close();
        }
    }

    private static SettingsWindow Open(AppSettings settings, RecordingAi ai, Action<AppSettings> save) =>
        new(settings, save, writingCoach: ai, grammarLibrary: GrammarLessonLibrary.InMemory(ai), vocabularyChecker: ai, pteWritingCoach: ai);

    private static T Page<T>(SettingsWindow window, SettingsPageId id, string field)
    {
        window.NavigateTo(id);
        return (T)typeof(SettingsWindow).GetField(field, Hidden)!.GetValue(window)!;
    }

    private static void Choose(SettingsWindow window, string code)
    {
        var display = Page<DisplayPage>(window, SettingsPageId.Display, "DisplayPageControl");
        ((ComboBox)display.FindName("NativeLanguageComboBox")).SelectedItem = MeaningLanguages.FindNative(code);
        Pump();
    }

    private static void Click(SettingsWindow window, string handler) =>
        typeof(SettingsWindow).GetMethod(handler, Hidden)!.Invoke(window, [window, new RoutedEventArgs()]);

    private static string Text(FrameworkElement root, string name) => ((TextBlock)root.FindName(name)).Text;

    private static List<string> StageTexts(RoadmapPage page) => Texts((DependencyObject)page.FindName("StagesPanel")).ToList();

    private static IEnumerable<string> Texts(DependencyObject parent)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>())
        {
            if (child is TextBlock text)
                yield return text.Text;
            foreach (var nested in Texts(child))
                yield return nested;
        }
    }

    private static IEnumerable<string> Labels(DependencyObject parent)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>())
        {
            if (child is Button { Content: string label })
                yield return label;
            foreach (var nested in Labels(child))
                yield return nested;
        }
    }

    private static void Wait(Task task)
    {
        for (var i = 0; i < 100 && !task.IsCompleted; i++)
            Pump();
        Assert.IsTrue(task.IsCompleted, "The fake AI answers at once, so the call should be finished.");
        task.GetAwaiter().GetResult();
        Pump();
    }

    private static void Pump() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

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
        if (exception is not null)
            ExceptionDispatchInfo.Capture(exception).Throw();
    }

    /// <summary>Every AI the pages use, answering at once and noting the language each call was made in.</summary>
    private sealed class RecordingAi : IWritingCoach, IPteWritingCoach, IGrammarTutor, IVocabularyChecker
    {
        public List<string> Calls { get; } = [];

        /// <summary>The calls without repeats in a row: Writing also asks for the next sentence in advance.</summary>
        public List<string> Summary => Calls.Where((call, i) => i == 0 || call != Calls[i - 1]).ToList();

        public Task<WritingPrompt> GenerateAsync(WritingRequest request, CancellationToken cancellationToken = default)
        {
            Calls.Add($"writing {request.NativeLanguage}");
            return Task.FromResult(new WritingPrompt("…", "I go to work.", "Daily life", request.Level, WritingTips.Empty)
            { Mode = request.Mode, NativeLanguage = request.NativeLanguage });
        }

        public Task<WritingFeedback> CheckAsync(WritingPrompt prompt, string translation, WritingExplanationLanguage language, CancellationToken cancellationToken = default)
        {
            Calls.Add($"writing check {prompt.NativeLanguage}");
            return Task.FromResult(new WritingFeedback(95, WritingVerdict.Correct, "I go to work.", null, "Good.", []));
        }

        public Task<PteTask> GenerateAsync(PteGenerateRequest request, CancellationToken cancellationToken = default)
        {
            Calls.Add($"pte {request.NativeLanguage}");
            return Task.FromResult(new PteTask
            {
                Id = Guid.NewGuid(), CreatedAt = DateTimeOffset.Now, Level = request.Level, TopicKey = request.Topic.Key, TopicName = request.Topic.Name,
                Title = "A trip", Situation = "Write about a trip.", Points = ["Where", "When"], Tips = WritingTips.Empty,
                VietnameseTranslation = "…", TranslationLanguage = request.NativeLanguage
            });
        }

        public Task<PteReview> ReviewAsync(PteTask task, string text, WritingExplanationLanguage language, CancellationToken cancellationToken = default,
            string nativeLanguage = MeaningLanguages.Vietnamese)
        {
            Calls.Add($"pte review {nativeLanguage}");
            return Task.FromResult(new PteReview { OverallComment = "Reviewed.", ModelAnswer = "A model answer." });
        }

        public Task<GrammarLesson> CreateLessonAsync(GrammarTopic topic, WritingExplanationLanguage language, CancellationToken cancellationToken = default,
            string nativeLanguage = "vi")
        {
            Calls.Add($"lesson {nativeLanguage}");
            return Task.FromResult(AiGrammarTutor.ParseLesson("""
                {
                  "essence": "It is for things that are generally true.",
                  "form": [ { "label": "Positive", "pattern": "S + V", "example": "She works here." } ],
                  "uses": [ { "title": "Habits", "explanation": "Things you do regularly.", "example": "I walk to work." } ],
                  "signalWords": [ "always" ],
                  "contrast": "Use another tense for now.",
                  "commonMistakes": [ { "wrong": "She go.", "right": "She goes.", "why": "Add -es." } ],
                  "examples": [ { "english": "The train leaves at 8.", "vietnamese": "Tàu chạy lúc 8 giờ." } ],
                  "quiz": [ { "question": "He ___ coffee.", "options": ["drink", "drinks", "drinking"], "answerIndex": 1, "explanation": "Third person." } ]
                }
                """, topic, language, DateTimeOffset.Now) with { NativeLanguage = nativeLanguage });
        }

        public Task<IReadOnlyList<string>> TranslateMeaningsAsync(IReadOnlyList<MeaningToTranslate> items, MeaningLanguage language, CancellationToken cancellationToken = default)
        {
            Calls.Add($"meanings {language.Code}");
            return Task.FromResult<IReadOnlyList<string>>(items.Select(_ => "…").ToList());
        }

        public Task<MeaningGrade> GradeMeaningAsync(string phrase, string expectedMeaning, string answer, MeaningLanguage language, CancellationToken cancellationToken = default)
        {
            Calls.Add($"grade {language.Code}");
            return Task.FromResult(new MeaningGrade(true, "Right."));
        }
    }

    private sealed class NoopPlayer : IAudioPlayer
    {
        public bool IsPlaying => false;
        public Task PlayFileAsync(string filePath, Action onEnded, Action<Exception> onError) => Task.CompletedTask;
        public void Stop() { }
        public void Dispose() { }
    }
}
