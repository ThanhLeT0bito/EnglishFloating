using Avalonia.LogicalTree;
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
public sealed class SentenceWindowRenderTests
{
    [ClassInitialize]
    public static void Initialize(TestContext _) => AppBuilder.Configure<TestApplication>()
        .UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
        .SetupWithoutStarting();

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
            var body = (StackPanel)review.Content!;
            var input = body.Children.OfType<TextBox>().Single();
            var preview = body.Children.OfType<TextBlock>()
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
        var body = (StackPanel)review.Content!;
        var buttons = body.Children.OfType<StackPanel>().Single();
        var confirm = buttons.Children.OfType<Button>().Single(button => Equals(button.Content, "Confirm & add"));
        review.SetLoading();
        Assert.IsFalse(confirm.IsEnabled);
        review.SetProposal(["I go", "home."]);
        Assert.IsTrue(confirm.IsEnabled);
        Assert.IsTrue(body.Children.OfType<TextBlock>()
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
            var tabs = (TabControl)window.Content!;
            Assert.AreEqual(9, tabs.Items.Count());
            tabs.SelectedIndex = 3;
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.IsNotNull(window.CaptureRenderedFrame());
        }
        finally { window.Close(); }
    }

    [TestMethod]
    public void FlashcardSettings_CreatesCustomDeckAndCardThroughControls()
    {
        var controller = new MacAppController(AppSettings.Default, _ => { });
        var page = new FlashcardSettingsPage(controller);
        var body = (StackPanel)((ScrollViewer)page.Content!).Content!;
        var deckRow = body.Children.OfType<WrapPanel>().First();
        deckRow.Children.OfType<TextBox>().Single().Text = "Travel";
        deckRow.Children.OfType<Button>().Single(button => Equals(button.Content, "New deck"))
            .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Assert.AreEqual("Travel", controller.Settings.CustomFlashcardDecks.Single().Name);

        var fields = body.Children.OfType<TextBox>().ToArray();
        var cardRow = body.Children.OfType<WrapPanel>().Skip(1).First();
        var cardFields = cardRow.Children.OfType<TextBox>().ToArray();
        cardFields[0].Text = "boarding pass";
        fields[0].Text = "A document to board a plane.";
        fields[1].Text = "Show your boarding pass at the gate.";
        body.Children.OfType<WrapPanel>().Last().Children.OfType<Button>()
            .Single(button => Equals(button.Content, "Add card"))
            .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Assert.AreEqual("boarding pass", controller.Settings.CustomFlashcardDecks.Single().Cards.Single().Phrase);
    }

    [TestMethod]
    public async Task FlashcardSettings_AutoFillUsesGeminiExplanationWithoutSavingCard()
    {
        var controller = new MacAppController(AppSettings.Default, _ => { });
        var page = new FlashcardSettingsPage(controller, new NoopExplainer());
        var body = (StackPanel)((ScrollViewer)page.Content!).Content!;
        var cardRow = body.Children.OfType<WrapPanel>().Skip(1).First();
        cardRow.Children.OfType<TextBox>().First().Text = "business";
        Assert.IsTrue(await page.AutoFillWithAiAsync());
        Assert.AreEqual("meaning", body.Children.OfType<TextBox>().First().Text);
        Assert.AreEqual("example", body.Children.OfType<TextBox>().Skip(1).First().Text);
        Assert.AreEqual(0, controller.Settings.CustomFlashcardDecks.Count);
    }

    [TestMethod]
    public void FlashcardSettings_PreservesUnsentDeckNameAcrossBackgroundUpdates()
    {
        var controller = new MacAppController(AppSettings.Default, _ => { });
        var page = new FlashcardSettingsPage(controller);
        var body = (StackPanel)((ScrollViewer)page.Content!).Content!;
        var deckName = body.Children.OfType<WrapPanel>().First().Children.OfType<TextBox>().Single();
        deckName.Text = "New custom deck";
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        controller.Update(controller.Settings with { BackgroundOpacity = 0.7 });
        Assert.AreEqual("New custom deck", deckName.Text);
    }

    [TestMethod]
    public void SettingsRefresh_PreservesSelectedSentenceWhileOverlayChanges()
    {
        var controller = new MacAppController(AppSettings.Default, _ => { });
        var window = new SettingsWindow(controller, new NoopPhraser(), new MacKeychainApiKeyStore(),
            new MacLoginItemRegistration(), _ => { }, () => { });
        var tabs = (TabControl)window.Content!;
        var studyPage = (ScrollViewer)((TabItem)tabs.Items.First()!).Content!;
        var body = (StackPanel)studyPage.Content!;
        var sentences = body.Children.OfType<ListBox>().Single();
        var selected = (ListBoxItem)sentences.Items.First()!;
        sentences.SelectedItem = selected;
        var listName = body.Children.OfType<StackPanel>().Skip(1).First().Children.OfType<TextBox>().First();
        var sentenceInput = body.Children.OfType<TextBox>().Single();
        listName.Text = "Unsent list name";
        sentenceInput.Text = "Unsent sentence edit";
        var display = (StackPanel)((ScrollViewer)((TabItem)tabs.Items.Skip(1).First()!).Content!).Content!;
        var fontSize = display.Children.OfType<TextBox>().First();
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
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var tabs = (TabControl)window.Content!;
        var display = (StackPanel)((ScrollViewer)((TabItem)tabs.Items.Skip(1).First()!).Content!).Content!;
        var flashcard = display.Children.OfType<CheckBox>().Single(box => Equals(box.Content, "Show floating flashcard"));
        controller.Update(controller.Settings with { ShowFloatingFlashcard = true });
        Assert.AreEqual(true, flashcard.IsChecked);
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
            practice.GetLogicalDescendants().OfType<Button>().Single(button => Equals(button.Content, "Stop practice"))
                .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Assert.AreEqual(false, states.Last());
        }
        finally { practice.Close(); }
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
            Assert.AreEqual(1, panel.Children.OfType<TextBox>().Count());
            Assert.IsTrue(visibleTexts.All(t => t == "_"), $"Expected all hidden words to be '_', got: {string.Join(", ", visibleTexts)}");
        }
        finally { practice.Close(); }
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
