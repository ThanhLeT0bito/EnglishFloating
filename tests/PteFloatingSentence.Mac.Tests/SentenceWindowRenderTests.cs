using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Themes.Fluent;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows;
using PteFloatingSentence.Windows.Infrastructure;
using PteFloatingSentence.Mac.Infrastructure;

namespace PteFloatingSentence.Mac.Tests;

public sealed class TestApplication : Application
{
    public override void Initialize() => Styles.Add(new FluentTheme());
}

[TestClass]
public sealed partial class SentenceWindowRenderTests
{
    private static SynchronizationContext? _previousContext;

    [ClassInitialize]
    public static void Initialize(TestContext _)
    {
        _previousContext = SynchronizationContext.Current;
        AppBuilder.Configure<TestApplication>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .SetupWithoutStarting();
    }

    // Other test classes await real file I/O without pumping Avalonia's dispatcher.
    [ClassCleanup(ClassCleanupBehavior.EndOfClass)]
    public static void RestoreContext() => SynchronizationContext.SetSynchronizationContext(_previousContext);

    [TestMethod]
    public void SentenceWindow_CreatesVisibleInlinesForCurrentSentence()
    {
        var controller = new MacAppController(AppSettings.Default, _ => { });
        using var workflow = new VocabularyWorkflow(new NoopExplainer(), () => controller.Settings, controller.Update);
        var window = new SentenceWindow(controller, workflow, () => { });
        var surface = (Border)window.Content!;
        var row = (Grid)surface.Child!;
        var text = row.GetLogicalDescendants().OfType<SelectableTextBlock>().Single();
        Assert.IsNotNull(text.Inlines);
        Assert.IsTrue(text.Inlines.Count > 0);
    }

    [TestMethod]
    public void SentenceWindow_FitsItsContentWithoutLargeEmptyArea()
    {
        var controller = new MacAppController(AppSettings.Default, _ => { });
        using var workflow = new VocabularyWorkflow(new NoopExplainer(), () => controller.Settings, controller.Update);
        var window = new SentenceWindow(controller, workflow, () => { });
        window.Show();
        try
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.IsTrue(window.ClientSize.Height < 190, $"Unexpected height {window.ClientSize.Height}");
        }
        finally { window.Close(); }
    }

    [TestMethod]
    public void VocabularyCardsHaveBoundedScrollArea()
    {
        var controller = new MacAppController(AppSettings.Default, _ => { });
        using var workflow = new VocabularyWorkflow(new NoopExplainer(), () => controller.Settings, controller.Update);
        var window = new SentenceWindow(controller, workflow, () => { });
        var center = (StackPanel)((Grid)((Border)window.Content!).Child!).Children.OfType<ScrollViewer>().Single().Content!;
        var scroll = center.Children.OfType<ScrollViewer>().Single();
        Assert.IsTrue(scroll.MaxHeight is > 0 and <= 400);
    }

    [TestMethod]
    public void EntireSentenceAndVocabularyAreaCanScrollWhenContentExceedsWindow()
    {
        var controller = new MacAppController(AppSettings.Default, _ => { });
        using var workflow = new VocabularyWorkflow(new NoopExplainer(), () => controller.Settings, controller.Update);
        var window = new SentenceWindow(controller, workflow, () => { });
        var row = (Grid)((Border)window.Content!).Child!;
        var scroll = row.Children.OfType<ScrollViewer>().Single();
        Assert.IsTrue(scroll.MaxHeight <= 520);
    }

    [TestMethod]
    public void LargeSentenceAndManyVocabularyCardsStayWithinWindowWithScrollableOverflow()
    {
        var words = "One two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen twenty.";
        var vocabulary = words.Split(' ').Take(8).Select(word => new VocabularyItem(
            Guid.NewGuid(), word, word.ToLowerInvariant(), new string('m', 100), new string('e', 100),
            "/ipa/", VocabularyStatus.Ready)).ToArray();
        var defaults = AppSettings.Default;
        var list = StudyListRules.ActiveList(defaults) with
        {
            Sentences = [new StudySentence(Guid.NewGuid(), words, Vocabulary: vocabulary)]
        };
        var controller = new MacAppController(defaults with { StudyLists = [list], FontSize = 96 }, _ => { });
        using var workflow = new VocabularyWorkflow(new NoopExplainer(), () => controller.Settings, controller.Update);
        var window = new SentenceWindow(controller, workflow, () => { });
        window.Show();
        try
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            var scroll = ((Grid)((Border)window.Content!).Child!).Children.OfType<ScrollViewer>().Single();
            Assert.IsTrue(window.ClientSize.Height <= 600);
            Assert.IsTrue(scroll.Extent.Height > scroll.Viewport.Height, "Overflow should remain scrollable.");
        }
        finally { window.Close(); }
    }

    [TestMethod]
    public async Task SamePhraseCanBeAddedToAnotherSentence()
    {
        var defaults = AppSettings.Default;
        var originalList = StudyListRules.ActiveList(defaults);
        var first = new StudySentence(Guid.NewGuid(), "business matters.");
        var second = new StudySentence(Guid.NewGuid(), "business grows.");
        var list = originalList with { Sentences = [first, second], CurrentSentenceIndex = 0 };
        var controller = new MacAppController(defaults with { StudyLists = [list] }, _ => { });
        using var workflow = new VocabularyWorkflow(new NoopExplainer(), () => controller.Settings, controller.Update);
        var window = new SentenceWindow(controller, workflow, () => { });
        var text = ((Grid)((Border)window.Content!).Child!).GetLogicalDescendants().OfType<SelectableTextBlock>().Single();
        var add = typeof(SentenceWindow).GetMethod("AddSelectedVocabularyAsync", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        text.SelectionStart = 0;
        text.SelectionEnd = 8;
        await (Task)add.Invoke(window, null)!;
        controller.MoveCurrentSentence(1);
        text.SelectionStart = 0;
        text.SelectionEnd = 8;
        await (Task)add.Invoke(window, null)!;
        Assert.AreEqual(1, controller.ActiveList.Sentences[0].Vocabulary.Count);
        Assert.AreEqual(1, controller.ActiveList.Sentences[1].Vocabulary.Count);
    }

    [TestMethod]
    public void AiReview_EditingGroupsRefreshesWideGapPreview()
    {
        var review = new SentenceReviewWindow("I go home.", ["I go", "home."]);
        review.Show();
        try
        {
            var body = review.GetLogicalDescendants();
            var input = body.OfType<TextBox>().Single();
            var preview = body.OfType<TextBlock>()
                .Single(block => block.Text == "I go" + SentencePhrasing.WideGap + "home.");
            input.Text = "I walk\nhome.";
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.AreEqual("I walk" + SentencePhrasing.WideGap + "home.", preview.Text);
        }
        finally { review.Close(); }
    }

    [TestMethod]
    public void AiReview_LoadingPreventsConfirmationUntilProposalArrives()
    {
        var review = new SentenceReviewWindow("I go home.", []);
        var body = review.GetLogicalDescendants();
        var confirm = body.OfType<Button>().Single(button => Equals(button.Content, "Confirm & add"));
        review.SetLoading();
        Assert.IsFalse(confirm.IsEnabled);
        review.SetProposal(["I go", "home."]);
        Assert.IsTrue(confirm.IsEnabled);
        Assert.IsTrue(body.OfType<TextBlock>()
            .Any(block => block.Text == "I go" + SentencePhrasing.WideGap + "home."));
    }

    [TestMethod]
    public void SettingsWindow_CanRenderStudyListsAndFlashcardTabs()
    {
        var controller = new MacAppController(AppSettings.Default, _ => { });
        var window = new SettingsWindow(controller, new NoopPhraser(), new MacKeychainApiKeyStore(),
            new MacLoginItemRegistration(), _ => { }, () => { });
        window.Show();
        try
        {
            var frame = window.CaptureRenderedFrame();
            Assert.IsNotNull(frame);
            Assert.AreEqual(10, window.PageCount);
            window.SelectPage(SettingsPageId.Flashcards);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.IsNotNull(window.CaptureRenderedFrame());
        }
        finally { window.Close(); }
    }

    [TestMethod]
    public void Review_UpdatesProgressAndKeepsWritingHistoryIndependent()
    {
        var list = new StudyList(Guid.NewGuid(), "Campus", 10, 0, []);
        var controller = new MacAppController(AppSettings.Default with { StudyLists = [list], ActiveListId = list.Id }, _ => { });
        var page = new ReviewSettingsPage(controller, WritingHistoryBook.InMemory());
        var window = new Window { Content = page, Width = 530, Height = 360 };
        window.Show();
        try
        {
            var tabs = (TabControl)page.Content!;
            Assert.AreEqual(0, tabs.SelectedIndex);
            Assert.AreEqual("Progress", ((TabItem)tabs.Items[0]!).Header);
            Assert.AreEqual("Writing Mistakes", ((TabItem)tabs.Items[1]!).Header);
            bool Has(string text) => page.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == text);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.IsTrue(Has("No study progress yet"));
            var sentence = new StudySentence(Guid.NewGuid(), "Please return the book.", true,
                [new(Guid.NewGuid(), "return", "return"), new(Guid.NewGuid(), "book", "book", Status: VocabularyStatus.Failed)]);
            controller.Update(controller.Settings with { StudyLists = [list with { Sentences = [sentence] }] });
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.IsTrue(Has("1 of 1 sentences completed"));
            Assert.IsTrue(Has("Vocabulary: 2   ·   Pending or failed: 2"));
            Assert.IsTrue(Has("Campus"));
            var tab = (TabItem)tabs.Items[1]!;
            var point = tab.TranslatePoint(new Point(tab.Bounds.Width / 2, tab.Bounds.Height / 2), window)!.Value;
            window.MouseMove(point);
            window.MouseDown(point, Avalonia.Input.MouseButton.Left);
            window.MouseUp(point, Avalonia.Input.MouseButton.Left);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.AreEqual(1, tabs.SelectedIndex);
            Assert.IsTrue(Has("No recorded writing mistakes yet. Complete a PTE Writing check to record mistakes here."));
            Assert.IsFalse(Has("Campus"));
        }
        finally { window.Close(); }
    }

    [TestMethod]
    public void Review_LongListsScrollAndOnlyLatestFiftyMistakesAreShown()
    {
        var lists = Enumerable.Range(1, 20).Select(i => new StudyList(Guid.NewGuid(), $"List {i}", 10, 0,
            [new StudySentence(Guid.NewGuid(), "A sentence.")])).ToArray();
        var mistakes = Enumerable.Range(1, 51).Select(i => new WritingMistake(DateTimeOffset.UnixEpoch.AddDays(i),
            WritingPracticeMode.PteWriting, WritingIssueType.Grammar, WritingSkillTag.Tense,
            "go", "went", $"Explanation {i}", "Prompt", "I go.", "I went.")).ToArray();
        var history = new WritingHistoryBook(new InMemoryWritingHistoryStore(new WritingHistory { Mistakes = mistakes }));
        var controller = new MacAppController(AppSettings.Default with { StudyLists = lists, ActiveListId = lists[0].Id }, _ => { });
        var page = new ReviewSettingsPage(controller, history);
        var window = new Window { Content = page, Width = 530, Height = 360 };
        window.Show();
        try
        {
            var tabs = (TabControl)page.Content!;
            for (int i = 0; i < 2; i++)
            {
                tabs.SelectedIndex = i;
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                var scroll = page.GetVisualDescendants().OfType<ScrollViewer>().Single(v => v.Content is StackPanel);
                var rows = (StackPanel)scroll.Content!;
                Assert.AreEqual(i == 0 ? 20 : 50, rows.Children.Count);
                scroll.ScrollToEnd();
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                Assert.IsTrue(scroll.Offset.Y > 0);
                Assert.AreEqual(scroll.Extent.Height, scroll.Viewport.Height + scroll.Offset.Y, 1);
                if (i == 1)
                {
                    var explanations = rows.GetLogicalDescendants().OfType<TextBlock>()
                        .Where(t => t.Text?.StartsWith("Explanation ") == true).Select(t => t.Text).ToArray();
                    Assert.AreEqual("Explanation 51", explanations.First());
                    Assert.AreEqual("Explanation 2", explanations.Last());
                    Assert.AreEqual(51, history.Current.Mistakes.Count);
                    history.Clear();
                    Assert.AreEqual(0, rows.Children.Count);
                }
            }
        }
        finally { window.Close(); }
    }

    private static void FlashClick(Control page, string label) =>
        page.GetLogicalDescendants().OfType<Button>().First(b => b.Name == label || Equals(b.Content, label))
            .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

    private static TextBox Field(Control page, string name) =>
        page.GetLogicalDescendants().OfType<TextBox>().Single(b => b.Name == name);

    private static void CreateDeck(FlashcardSettingsPage page)
    {
        FlashClick(page, "+ New Custom Deck");
        Field(page, "DeckName").Text = "Travel";
        FlashClick(page, "Save");
        FlashClick(page, "+ Add Card");
    }

    [TestMethod]
    public void FloatingFlashcard_ClickToFlipThenListenAndRate()
    {
        var controller = new MacAppController(AppSettings.Default, _ => { });
        var manager = new MacFlashcardManager(controller);
        manager.CreateDeck("Campus");
        manager.AddCard("borrow", null, "Take temporarily.", "Borrow a pen.");
        manager.AddCard("return", null, "Give back.", "Return a pen.");
        var audio = new TestPlayback();
        var window = new FlashcardWindow(controller, () => { }, audio);
        window.Show();
        try
        {
            Button Find(string title) => window.GetLogicalDescendants().OfType<Button>()
                .Single(b => b.Name == title || Equals(b.Content, title));
            void Click(string title)
            {
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                var target = Find(title);
                var point = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window)!.Value;
                window.MouseMove(point);
                window.MouseDown(point, Avalonia.Input.MouseButton.Left);
                window.MouseUp(point, Avalonia.Input.MouseButton.Left);
            }
            window.Width = window.MinWidth;
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            foreach (var name in new[] { "Previous", "Next" })
            {
                var arrow = Find(name);
                Assert.IsTrue(arrow.Bounds.Width >= 40 && arrow.Bounds.Height >= 34);
            }
            Assert.IsTrue(Find("Previous").Bounds.Right <= ((Control)Find("Again").Parent!).Bounds.Left);
            Assert.IsTrue(Find("Next").Bounds.Left >= ((Control)Find("Remembered").Parent!).Bounds.Right);
            Click("Next");
            Assert.IsTrue(window.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text == "return"));
            Click("Previous");
            Assert.IsTrue(window.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text == "borrow"));
            Assert.IsFalse(Find("Remembered").IsEnabled);
            Click("FlipCard");
            Assert.IsTrue(Find("Remembered").IsEnabled);
            Click("🔊");
            Assert.AreEqual(1, audio.Clicks);
            Click("Remembered");
            Assert.AreEqual(FlashcardLearningState.Remembered, controller.Settings.FlashcardProgress.Single().State);
            Assert.IsFalse(Find("Remembered").IsEnabled);
        }
        finally { window.Close(); }
    }

    [TestMethod]
    public void FlashcardSettings_CreatesCustomDeckAndCardThroughControls()
    {
        var controller = new MacAppController(AppSettings.Default, _ => { });
        var page = new FlashcardSettingsPage(controller);
        CreateDeck(page);
        Field(page, "Phrase").Text = "boarding pass";
        Field(page, "Meaning").Text = "A document to board a plane.";
        Field(page, "Example").Text = "Show your boarding pass at the gate.";
        FlashClick(page, "Save");
        Assert.AreEqual(0, controller.Settings.CustomFlashcardDecks.Count);
        FlashClick(page, "Save changes");
        var deck = controller.Settings.CustomFlashcardDecks.Single();
        Assert.AreEqual("Travel", deck.Name);
        Assert.AreEqual("boarding pass", deck.Cards.Single().Phrase);
        FlashClick(page, "Edit");
        Field(page, "Phrase").Text = "ticket";
        FlashClick(page, "Save");
        FlashClick(page, "Cancel");
        FlashClick(page, "Edit");
        Assert.AreEqual("boarding pass", Field(page, "Phrase").Text);
    }

    [TestMethod]
    public void FlashcardSettings_StudyAndCheckSaveProgress()
    {
        var controller = new MacAppController(AppSettings.Default, _ => { });
        var page = new FlashcardSettingsPage(controller);
        CreateDeck(page);
        Field(page, "Phrase").Text = "borrow";
        Field(page, "Meaning").Text = "Take temporarily";
        Field(page, "Example").Text = "Borrow a pen.";
        FlashClick(page, "Save");
        FlashClick(page, "Start Studying");
        FlashClick(page, "FlipCard");
        FlashClick(page, "Hard");
        FlashClick(page, "Exit Study (Esc)");
        FlashClick(page, "✓ Check words");
        var listen = page.GetLogicalDescendants().OfType<Button>().Single(b => Equals(b.Content, "🔊 Listen"));
        Assert.IsFalse(listen.IsVisible);
        Field(page, "Answer").Text = "borrow";
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        FlashClick(page, "Check (Enter)");
        Assert.IsTrue(listen.IsVisible);
        FlashClick(page, "See result (Enter)");
        FlashClick(page, "Exit Check (Esc)");
        controller.Update(controller.Settings with { BackgroundOpacity = 0.7 });
        FlashClick(page, "Save changes");
        Assert.AreEqual(0.7, controller.Settings.BackgroundOpacity);
        Assert.AreEqual(2, controller.Settings.FlashcardProgress.Single().ReviewCount);
    }

    [TestMethod]
    public async Task FlashcardSettings_AutoFillUsesGeminiExplanationWithoutSavingCard()
    {
        var controller = new MacAppController(AppSettings.Default, _ => { });
        var page = new FlashcardSettingsPage(controller, new NoopExplainer());
        CreateDeck(page);
        Field(page, "Phrase").Text = "business";
        Assert.IsTrue(await page.AutoFillWithAiAsync());
        Assert.AreEqual("meaning", Field(page, "Meaning").Text);
        Assert.AreEqual("example", Field(page, "Example").Text);
        Assert.AreEqual(0, controller.Settings.CustomFlashcardDecks.Count);
    }

    [TestMethod]
    public void FlashcardSettings_PreservesUnsentDeckNameAcrossBackgroundUpdates()
    {
        var controller = new MacAppController(AppSettings.Default, _ => { });
        var page = new FlashcardSettingsPage(controller);
        var window = new Window { Content = page };
        window.Show();
        try
        {
            FlashClick(page, "+ New Custom Deck");
            Field(page, "DeckName").Text = "New custom deck";
            controller.Update(controller.Settings with { BackgroundOpacity = 0.7 });
            Assert.AreEqual("New custom deck", Field(page, "DeckName").Text);
        }
        finally { window.Close(); }
    }

    [TestMethod]
    public void StudyListChangesAreStagedAndCancelRestoresTheSavedVersion()
    {
        var controller = new MacAppController(AppSettings.Default, _ => { });
        var window = new SettingsWindow(controller, new NoopPhraser(), new MacKeychainApiKeyStore(),
            new MacLoginItemRegistration(), _ => { }, () => { });
        void Click(string label) => window.GetLogicalDescendants().OfType<Button>()
            .Single(b => Equals(b.Content, label)).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        var lists = window.GetLogicalDescendants().OfType<ListBox>().Single(b => b.Name == "StudyListList");
        var original = controller.ActiveList;
        Click("＋ New study list");
        Assert.AreEqual(controller.Settings.StudyLists.Count + 1, lists.ItemCount);
        var input = window.GetLogicalDescendants().OfType<TextBox>().Single(t => t.AcceptsReturn);
        input.Text = "Our lecture starts at nine.";
        Click("＋ Add sentence");
        Click("Make active");
        Assert.AreEqual(original.Id, controller.ActiveList.Id);
        controller.Update(controller.Settings with { BackgroundOpacity = 0.6 });
        Click("Save changes");
        Assert.AreEqual("Our lecture starts at nine.", controller.ActiveList.Sentences.Single().Text);
        Assert.AreEqual(0.6, controller.Settings.BackgroundOpacity);
        Click("Delete list");
        Click("Cancel");
        Assert.AreEqual(controller.Settings.StudyLists.Count, lists.ItemCount);
        Assert.AreEqual("Our lecture starts at nine.", controller.ActiveList.Sentences.Single().Text);
        Click("Delete list");
        Click("Save changes");
        Assert.AreEqual(original.Id, controller.ActiveList.Id);
    }

    [TestMethod]
    public void StudyListPracticeUsesSelectedListAndRejectsInvalidTarget()
    {
        var controller = new MacAppController(AppSettings.Default, _ => { });
        StudyList? started = null;
        var window = new SettingsWindow(controller, new NoopPhraser(), new MacKeychainApiKeyStore(),
            new MacLoginItemRegistration(), list => started = list, () => { });
        var target = window.GetLogicalDescendants().OfType<TextBox>().Single(t => t.PlaceholderText == "Daily target");
        var start = window.GetLogicalDescendants().OfType<Button>().Single(b => Equals(b.Content, "▶ Start practice"));
        target.Text = "0";
        start.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Assert.IsNull(started);
        target.Text = "17";
        start.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Assert.AreEqual(17, started?.TargetSentenceCount);
    }

    [TestMethod]
    public void SettingsRefresh_PreservesSelectedSentenceWhileOverlayChanges()
    {
        var controller = new MacAppController(AppSettings.Default, _ => { });
        var window = new SettingsWindow(controller, new NoopPhraser(), new MacKeychainApiKeyStore(),
            new MacLoginItemRegistration(), _ => { }, () => { });
        window.SelectPage(SettingsPageId.Sentences);
        var sentences = window.GetLogicalDescendants().OfType<ListBox>().Single(b => b.Name == "SentenceList");
        var selected = (ListBoxItem)sentences.Items.First()!;
        sentences.SelectedItem = selected;
        var listName = window.GetLogicalDescendants().OfType<TextBox>().First(tb => tb.PlaceholderText == "List name");
        var sentenceInput = window.GetLogicalDescendants().OfType<TextBox>().Single(tb => tb.AcceptsReturn);
        listName.Text = "Unsent list name";
        sentenceInput.Text = "Unsent sentence edit";
        window.SelectPage(SettingsPageId.Display);
        var fontSize = window.GetLogicalDescendants().OfType<TextBox>().First(tb => tb.PlaceholderText == "Font size (12–96)");
        fontSize.Text = "44";
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        controller.Update(controller.Settings with { BackgroundOpacity = 0.6 });
        Assert.AreEqual(selected.Tag, ((ListBoxItem)sentences.SelectedItem!).Tag);
        Assert.AreEqual("Unsent list name", listName.Text);
        Assert.AreEqual("Unsent sentence edit", sentenceInput.Text);
        Assert.AreEqual("44", fontSize.Text);
    }

    [TestMethod]
    public void SettingsRefresh_AppliesExternalDisplayChangeWhenNoUserEditExists()
    {
        var controller = new MacAppController(AppSettings.Default, _ => { });
        var window = new SettingsWindow(controller, new NoopPhraser(), new MacKeychainApiKeyStore(),
            new MacLoginItemRegistration(), _ => { }, () => { });
        window.SelectPage(SettingsPageId.Display);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var flashcard = window.GetLogicalDescendants().OfType<CheckBox>().Single(box => Equals(box.Content, "Show floating flashcard"));
        controller.Update(controller.Settings with { ShowFloatingFlashcard = true });
        Assert.AreEqual(true, flashcard.IsChecked);
    }

    [TestMethod]
    public void PracticePage_ChecksSkipsAndStagesOnlyPracticeChanges()
    {
        var list = new StudyList(Guid.NewGuid(), "Test", 10, 0, [new StudySentence(Guid.NewGuid(), "Hello world.")]);
        var controller = new MacAppController(AppSettings.Default with { StudyLists = [list], ActiveListId = list.Id }, _ => { });
        var window = new SettingsWindow(controller, new NoopPhraser(), new MacKeychainApiKeyStore(),
            new MacLoginItemRegistration(), _ => { }, () => { });
        var name = window.GetLogicalDescendants().OfType<TextBox>().Single(t => t.PlaceholderText == "List name");
        name.Text = "Uncommitted";
        window.SelectPage(SettingsPageId.Practice);
        T Find<T>(string id) where T : Control => window.GetLogicalDescendants().OfType<T>().Single(t => t.Name == id);
        void Click(string label) => window.GetLogicalDescendants().OfType<Button>()
            .Single(b => Equals(b.Content, label)).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Find<ComboBox>("PracticeModeSelector").SelectedIndex = 1;
        Find<TextBox>("PracticeAnswer").Text = "bad";
        Click("Check answer");
        Assert.AreEqual("Answer: Hello", Find<TextBlock>("RevealedAnswer").Text);
        Find<TextBox>("PracticeAnswer").Text = "Hello";
        Click("Check answer");
        Click("Skip word");
        Assert.IsTrue(Find<Border>("CompletionPanel").IsVisible);
        Assert.IsFalse(controller.ActiveList.Sentences[0].IsCompleted);
        Click("Save changes");
        Assert.AreEqual(PracticeMode.ListenAndWrite, controller.Settings.PracticeMode);
        Assert.IsTrue(controller.ActiveList.Sentences[0].IsCompleted);
        Assert.AreEqual("Test", controller.ActiveList.Name);
        Click("Restart list");
        Click("Cancel");
        Assert.IsTrue(Find<Border>("CompletionPanel").IsVisible);
        Click("Restart list");
        Click("Save changes");
        Assert.IsFalse(controller.ActiveList.Sentences[0].IsCompleted);
        Assert.AreEqual("Uncommitted", name.Text);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Previous_HidesCompletedAnswersWithoutErasingSavedProgress(bool floating)
    {
        var list = new StudyList(Guid.NewGuid(), "Repeat", 10, 0, [
            new StudySentence(Guid.NewGuid(), "Hello world.", true), new StudySentence(Guid.NewGuid(), "Good morning.")]);
        var controller = new MacAppController(AppSettings.Default with
            { StudyLists = [list], ActiveListId = list.Id, PracticeMode = PracticeMode.ListenAndWrite }, _ => { });
        Window window;
        if (floating)
        {
            var practice = new PracticeWindow(controller, () => {}, _ => {});
            practice.Start(list);
            window = practice;
        }
        else
        {
            window = new Window { Content = new PracticeSettingsPage(controller, null), Width = 900, Height = 500 };
            window.Show();
        }
        try
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            void Click(string label) => window.GetLogicalDescendants().OfType<Button>()
                .Single(b => Equals(b.Content, label)).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Click(floating ? "‹" : "Previous sentence");
            var input = window.GetLogicalDescendants().OfType<TextBox>().Single(t => !t.IsReadOnly);
            Assert.IsTrue(string.IsNullOrEmpty(input.Text));
            Assert.IsTrue(input.IsFocused);
            Assert.IsTrue(controller.ActiveList.Sentences[0].IsCompleted);
            window.KeyTextInput("Hello");
            input.RaiseEvent(new Avalonia.Input.KeyEventArgs { RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent, Key = Avalonia.Input.Key.Enter });
            Assert.IsTrue(window.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text == "Hello") ||
                window.GetLogicalDescendants().OfType<TextBox>().Any(t => t.IsReadOnly && t.Text == "Hello"));
            Click(floating ? "Skip" : "Skip word");
            Assert.IsFalse(controller.ActiveList.Sentences[1].IsCompleted);
        }
        finally { window.Close(); }
    }

    [TestMethod]
    public void PracticePage_ChangesSentenceAndHandlesAnEmptyList()
    {
        var list = new StudyList(Guid.NewGuid(), "Test", 10, 0, [
            new StudySentence(Guid.NewGuid(), "Hello there."), new StudySentence(Guid.NewGuid(), "Good morning.")]);
        var empty = new StudyList(Guid.NewGuid(), "Empty", 10, 0, []);
        var controller = new MacAppController(AppSettings.Default with { StudyLists = [list,empty], ActiveListId = list.Id }, _ => { });
        var window = new SettingsWindow(controller, new NoopPhraser(), new MacKeychainApiKeyStore(),
            new MacLoginItemRegistration(), _ => { }, () => { });
        window.SelectPage(SettingsPageId.Practice);
        var progress = window.GetLogicalDescendants().OfType<TextBlock>().Single(t => t.Name == "PracticeProgress");
        window.GetLogicalDescendants().OfType<Button>().Single(b => Equals(b.Content, "Next sentence"))
            .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Assert.AreEqual("Sentence 2 of 2", progress.Text);
        window.GetLogicalDescendants().OfType<ComboBox>().Single(t => t.Name == "StudyListSelector").SelectedIndex = 1;
        Assert.AreEqual("No sentences", progress.Text);
        Assert.AreEqual(list.Id, controller.ActiveList.Id);
    }

    [TestMethod]
    public void PracticeWindow_NotifiesOverlayLifecycle()
    {
        var controller = new MacAppController(AppSettings.Default, _ => { });
        var states = new List<bool>();
        var practice = new PracticeWindow(controller, () => { }, active => states.Add(active));
        practice.Start(controller.ActiveList);
        try
        {
            Assert.AreEqual(true, states.Last());
            practice.GetLogicalDescendants().OfType<Button>().Single(button => Equals(button.Content, "✕ Exit"))
                .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Assert.AreEqual(false, states.Last());
        }
        finally { practice.Close(); }
    }

    [TestMethod]
    public void FloatingPractice_HoverNavigationAndProgressFollowTheSavedList()
    {
        var list = new StudyList(Guid.NewGuid(), "Test", 10, 0, [
            new StudySentence(Guid.NewGuid(), "Hello there."), new StudySentence(Guid.NewGuid(), "Good morning.")]);
        var controller = new MacAppController(AppSettings.Default with { StudyLists = [list], ActiveListId = list.Id }, _ => { });
        var window = new PracticeWindow(controller, () => { }, _ => { });
        window.Start(list);
        try
        {
            var next = window.GetLogicalDescendants().OfType<Button>().Single(b => Equals(b.Content, "›"));
            window.MouseMove(new Point(400, 30));
            Assert.IsTrue(next.IsVisible);
            next.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Assert.IsTrue(window.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text == "Practice · Sentence 2 of 2"));
            controller.Update(StudyListRules.MarkSentenceCompleted(controller.Settings, list.Id, list.Sentences[0].Id, true));
            controller.Update(StudyListRules.MarkSentenceCompleted(controller.Settings, list.Id, list.Sentences[1].Id, true));
            var restart = window.GetLogicalDescendants().OfType<Button>().Single(b => Equals(b.Content, "Restart"));
            Assert.IsTrue(restart.IsEffectivelyVisible);
            restart.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Assert.IsTrue(controller.ActiveList.Sentences.All(s => !s.IsCompleted));
        }
        finally { window.Close(); }
    }

    [TestMethod]
    public void PracticeWindow_ListenAndWrite_HidesAllWords()
    {
        var defaults = AppSettings.Default;
        var list = StudyListRules.ActiveList(defaults) with
        {
            Sentences = [new StudySentence(Guid.NewGuid(), "The bus arrives soon.")]
        };
        var controller = new MacAppController(defaults with { StudyLists = [list], PracticeMode = PracticeMode.ListenAndWrite }, _ => { });
        var practice = new PracticeWindow(controller, () => { }, _ => { });
        practice.Start(controller.ActiveList);
        try
        {
            var panel = practice.GetLogicalDescendants().OfType<WrapPanel>().Single();
            var visibleTexts = panel.Children.OfType<TextBlock>().Select(t => t.Text).ToArray();
            var input = panel.GetLogicalDescendants().OfType<TextBox>().Single();
            Assert.IsTrue(input.IsEnabled);
            Assert.AreEqual(3, visibleTexts.Length);
            Assert.IsTrue(visibleTexts.All(t => t == "_"), $"Expected all hidden words to be '_', got: {string.Join(", ", visibleTexts)}");
        }
        finally { practice.Close(); }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AudioClick_KeepsTypingInTheCurrentWord(bool floating)
    {
        var controller = new MacAppController(AppSettings.Default with { PracticeMode = PracticeMode.ListenAndWrite }, _ => { });
        using var audio = new TestPlayback();
        Window window;
        if (floating)
        {
            var practice = new PracticeWindow(controller, () => { }, _ => { }, audio);
            practice.Start(controller.ActiveList);
            window = practice;
        }
        else
        {
            window = new Window { Width = 900, Height = 500, Content = new PracticeSettingsPage(controller, audio) };
            window.Show();
        }
        try
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            var input = window.GetLogicalDescendants().OfType<TextBox>().Single(t => !t.IsReadOnly);
            var play = window.GetLogicalDescendants().OfType<Button>().Single(b => Equals(b.Content, "🔊"));
            input.Focus();
            void ClickAudio()
            {
                var point = play.TranslatePoint(new Point(play.Bounds.Width / 2, play.Bounds.Height / 2), window)!.Value;
                window.MouseMove(point);
                window.MouseDown(point, Avalonia.Input.MouseButton.Left);
                window.MouseUp(point, Avalonia.Input.MouseButton.Left);
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                Assert.IsTrue(input.IsFocused, "Audio took focus from the answer.");
            }
            ClickAudio();
            Assert.AreEqual("_", input.PlaceholderText);
            window.KeyTextInput("ac");
            Assert.AreEqual("ac", input.Text);
            input.CaretIndex = 1;
            ClickAudio();
            window.KeyTextInput("b");
            Assert.AreEqual("abc", input.Text);
            ClickAudio();
            window.KeyTextInput("d");
            Assert.AreEqual("abdc", input.Text);
            Assert.AreEqual(3, audio.Clicks);
        }
        finally
        {
            if (window is PracticeWindow practice) practice.Stop();
            window.Close();
        }
    }

    private sealed class TestPlayback : ISentenceAudioPlayback
    {
        public int Clicks { get; private set; }
        public AudioPlaybackState State => new(false, Clicks % 2 == 1, null);
        public event Action<AudioPlaybackState>? StateChanged;
        public Task ToggleAsync(string text, string voice, double speed)
        {
            Clicks++;
            StateChanged?.Invoke(State);
            return Task.CompletedTask;
        }
        public void Stop() { }
        public void Dispose() { }
    }

    private sealed class NoopPhraser : ISentencePhraser
    {
        public Task<IReadOnlyList<string>> SuggestAsync(string sentence, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<string>>([sentence]);
    }


    private sealed class NoopExplainer : IVocabularyExplainer
    {
        public Task<VocabularyExplanation> ExplainAsync(string phrase, string sourceSentence = "", CancellationToken cancellationToken = default) =>
            Task.FromResult(new VocabularyExplanation("meaning", "example", "ipa"));
    }
}
