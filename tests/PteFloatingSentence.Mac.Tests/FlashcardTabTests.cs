using Avalonia.Controls;
using Avalonia.Threading;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Mac.Tests;

public sealed partial class SentenceWindowRenderTests
{
    // Complete requests manually, including responses arriving after cancellation.
    private sealed class DelayedFlashcardAi : IVocabularyChecker, IVocabularyExplainer
    {
        public TaskCompletionSource<MeaningGrade> Grade { get; private set; } = null!;
        public TaskCompletionSource<IReadOnlyList<string>> Translation { get; private set; } = null!;
        public TaskCompletionSource<VocabularyExplanation> Explanation { get; private set; } = null!;
        public CancellationToken Token { get; private set; }

        public Task<MeaningGrade> GradeMeaningAsync(string phrase, string expectedMeaning, string answer,
            MeaningLanguage language, CancellationToken cancellationToken = default)
        {
            Token = cancellationToken;
            Grade = new();
            return Grade.Task;
        }

        public Task<IReadOnlyList<string>> TranslateMeaningsAsync(IReadOnlyList<MeaningToTranslate> items,
            MeaningLanguage language, CancellationToken cancellationToken = default)
        {
            Token = cancellationToken;
            Translation = new();
            return Translation.Task;
        }

        public Task<VocabularyExplanation> ExplainAsync(string phrase, string sourceSentence = "",
            CancellationToken cancellationToken = default)
        {
            Token = cancellationToken;
            Explanation = new();
            return Explanation.Task;
        }
    }

    private static void SwitchAwayAndBack(Window window)
    {
        var page = window.Content;
        window.Content = new TextBlock();
        Dispatcher.UIThread.RunJobs();
        window.Content = page;
        Dispatcher.UIThread.RunJobs();
    }

    private static void WithFlashcardPage(bool saveCard,
        Action<Window, FlashcardSettingsPage, DelayedFlashcardAi, MacAppController> test)
    {
        var ai = new DelayedFlashcardAi();
        var controller = new MacAppController(AppSettings.Default with
        {
            VocabularyCheckDirection = VocabularyCheckDirection.WordToMeaning,
            FlashcardMeaningLanguage = MeaningLanguages.English
        }, _ => { });
        var page = new FlashcardSettingsPage(controller, explainer: ai, checker: ai);
        var window = new Window { Content = page, Width = 980, Height = 750 };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            CreateDeck(page);
            Field(page, "Phrase").Text = "borrow";
            Field(page, "Meaning").Text = "take temporarily";
            Field(page, "Example").Text = "I borrow a book.";
            Field(page, "Ipa").Text = "/borrow/";
            if (saveCard) FlashClick(page, "Save");
            test(window, page, ai, controller);
        }
        finally { window.Close(); }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Flashcards_GradingUnlocksImmediatelyAndIgnoresOldCompletion(bool throwsOnCancel)
    {
        WithFlashcardPage(true, (window, page, ai, controller) =>
        {
            FlashClick(page, "✓ Check words");
            var answer = Field(page, "Answer");
            answer.Text = "mượn";
            Press(page, "Check (Enter)");
            var first = ai.Grade;
            Assert.IsTrue(answer.IsReadOnly);
            SwitchAwayAndBack(window);
            Assert.IsTrue(ai.Token.IsCancellationRequested);
            Assert.IsFalse(answer.IsReadOnly);
            Assert.AreEqual("mượn", answer.Text);
            Assert.IsTrue(Visible<Button>(page).Single(b => Equals(b.Content, "◉")).IsEnabled);
            Assert.IsFalse(Visible<TextBlock>(page).Any(t => t.Text == "Checking…"));
            answer.Text = "take temporarily";
            Press(page, "Check (Enter)");
            if (throwsOnCancel) first.SetCanceled();
            else first.SetResult(new MeaningGrade(false, "obsolete"));
            Dispatcher.UIThread.RunJobs();
            Assert.IsTrue(answer.IsReadOnly);
            Assert.IsTrue(Visible<TextBlock>(page).Any(t => t.Text == "Checking…"));
            ai.Grade.SetResult(new MeaningGrade(true, "good"));
            Press(page, "See result (Enter)");
            FlashClick(page, "Exit Check (Esc)");
            FlashClick(page, "Save changes");
            Assert.AreEqual(1, controller.Settings.FlashcardProgress.Single().ReviewCount);
        });
    }

    [TestMethod]
    public void Flashcards_TranslationClearsOnDetachAndOldResultCannotOverwriteRetry()
    {
        WithFlashcardPage(true, (window, page, ai, controller) =>
        {
            var language = Visible<ComboBox>(page).Single(b => b.Items.Count == MeaningLanguages.ForFlashcards("vi").Count);
            bool Translating() => Visible<TextBlock>(page).Any(t => t.Text == "Translating meanings…");
            language.SelectedIndex = 1;
            Assert.IsTrue(Translating());
            var first = ai.Translation;
            SwitchAwayAndBack(window);
            Assert.IsTrue(ai.Token.IsCancellationRequested);
            Assert.IsFalse(Translating());
            language.SelectedIndex = 0;
            language.SelectedIndex = 1;
            first.SetResult(["obsolete"]);
            Assert.IsTrue(Translating());
            ai.Translation.SetResult(["mượn"]);
            Assert.IsFalse(Translating());
            FlashClick(page, "Save changes");
            Assert.AreEqual("mượn", controller.Settings.MeaningTranslations.Single().Text);
        });
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Flashcards_TabSwitchPreservesAddAndEditDrafts(bool editing)
    {
        WithFlashcardPage(editing, (window, page, ai, controller) =>
        {
            if (editing) FlashClick(page, "Edit");
            Field(page, "Phrase").Text = "lend";
            Field(page, "Meaning").Text = "cho mượn";
            SwitchAwayAndBack(window);
            Assert.AreEqual("lend", Field(page, "Phrase").Text);
            Assert.AreEqual("cho mượn", Field(page, "Meaning").Text);
            Assert.AreEqual("I borrow a book.", Field(page, "Example").Text);
            Assert.AreEqual("/borrow/", Field(page, "Ipa").Text);
            Assert.AreEqual(0, controller.Settings.CustomFlashcardDecks.Count);
            FlashClick(page, "Save");
            FlashClick(page, "Edit");
            Assert.AreEqual("lend", Field(page, "Phrase").Text);
        });
    }

    [TestMethod]
    public void Flashcards_DetachCancelsAutofillAndAllowsFreshRequest()
    {
        WithFlashcardPage(false, (window, page, ai, controller) =>
        {
            const string fill = "✨ Auto-fill with AI";
            Press(page, fill);
            var first = ai.Explanation;
            SwitchAwayAndBack(window);
            Assert.IsTrue(ai.Token.IsCancellationRequested);
            Assert.IsFalse(Visible<TextBlock>(page).Any(t => t.Text == "Generating explanation…"));
            Press(page, fill);
            Assert.IsFalse(ai.Token.IsCancellationRequested);
            ai.Explanation.SetResult(new VocabularyExplanation("new", "new example", "new ipa"));
            first.SetResult(new VocabularyExplanation("old", "old example", "old ipa"));
            Dispatcher.UIThread.RunJobs();
            Assert.AreEqual("new", Field(page, "Meaning").Text);
        });
    }
}
