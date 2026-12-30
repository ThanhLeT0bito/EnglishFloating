using System.Windows;
using System.Windows.Controls;
using TextBox = System.Windows.Controls.TextBox;
using ListBoxItem = System.Windows.Controls.ListBoxItem;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows;

public partial class SettingsWindow : Window
{
    private readonly StudyListDraft _draft;
    private readonly ProtectedApiKeyStore? _apiKeyStore;
    private readonly ProtectedApiKeyStore? _groqKeyStore;
    private readonly ProtectedApiKeyStore? _claudeKeyStore;
    private bool _groqKeyConfigured;
    private bool _claudeKeyConfigured;
    private bool _groqKeyCleared;
    private bool _claudeKeyCleared;
    private readonly IVocabularyExplainer? _explainer;
    private bool _isRendering;
    private bool _apiKeyConfigured;
    private bool _apiKeyCleared;
    private readonly EventHandler<Guid> _setupPageStartPracticeHandler;
    private readonly WritingHistoryBook _writingHistory;
    private readonly ISentencePhraser? _sentencePhraser;
    private readonly ISentenceSplitter? _sentenceSplitter;
    private readonly IWritingCoach? _writingCoach;
    private readonly GrammarLessonLibrary? _grammarLibrary;
    private readonly IVocabularyChecker? _vocabularyChecker;
    private readonly IPteWritingCoach _pteWritingCoach;
    private readonly PteWritingLibrary _pteWritingLibrary;
    private readonly AiTranscriptAssistant? _transcriptAssistant;
    private readonly AiPteAuthor? _pteAuthor;
    private readonly AiSwtReviewer? _swtReviewer;
    private PtePage? PtePageControl;
    private RoadmapSession? _roadmapSession;
    private WindowState _restoreState = WindowState.Maximized;

    // Lazy-loaded pages (each is instantiated on first visit or FindName lookup to keep RAM low).
    private SetupPage? SetupPageControl;
    private DisplayPage? DisplayPageControl;
    private ReviewPracticePage? ReviewPracticePageControl;
    private RoadmapPage? RoadmapPageControl;
    private WritingPage? WritingPageControl;
    private PteWritingPage? PteWritingPageControl;
    private GrammarPage? GrammarPageControl;
    private ConversationPage? ConversationPageControl;
    private LiveTranscriptPage? LiveTranscriptPageControl;
    private GeminiPage? GeminiPageControl;
    private FlashcardsPage? FlashcardsPageControl;

    public event EventHandler<Guid>? StartPracticeRequested;

    public SettingsPageId SelectedPage { get; private set; } = SettingsPageId.Setup;
    public FrameworkElement SectionFlashcards => FlashcardsSection;

    /// <summary>The size to come back to after being minimized: maximized, unless the learner made the window smaller.</summary>
    public WindowState RestoreState => _restoreState;

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        if (WindowState != WindowState.Minimized)
            _restoreState = WindowState;
        ApplyTopmost();
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        ApplyTopmost();
        // Maximized, come back above the floating sentence and flashcard windows, which are always on top.
        if (WindowState == WindowState.Maximized)
        {
            Topmost = false;
            Topmost = true;
        }
    }

    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);
        ApplyTopmost();
    }

    /// <summary>
    /// Settings sits above the floating sentence and flashcard windows. Maximized and always on top would also hide
    /// every other app, so a maximized window is on top only while it is the active window.
    /// </summary>
    private void ApplyTopmost() => Topmost = WindowState != WindowState.Maximized || IsActive;

    /// <summary>
    /// On the practice pages Enter and Esc never reach Save changes / Cancel: Enter there means "check" or "next
    /// sentence", and closing Settings would end today's session and lose the current exercise. Children handle the
    /// keys first (KeyDown bubbles), so text boxes, buttons and drop-downs keep their own Enter and Esc.
    /// </summary>
    private void SettingsWindow_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Handled || SelectedPage is not (SettingsPageId.Writing or SettingsPageId.PteWriting or SettingsPageId.Grammar or SettingsPageId.Roadmap or SettingsPageId.PteSkills))
            return;

        if (SelectedPage == SettingsPageId.PteWriting && e.Key == System.Windows.Input.Key.H
            && (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Control) != 0)
        {
            e.Handled = true;
            PteWritingPageControl?.RevealNextTip();
            return;
        }

        if (SelectedPage == SettingsPageId.PteWriting && (e.Key is System.Windows.Input.Key.Enter or System.Windows.Input.Key.Return)
            && (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Control) != 0)
        {
            e.Handled = true;
            PteWritingPageControl?.CheckCurrentText();
            return;
        }

        if (e.Key == System.Windows.Input.Key.Escape)
        {
            e.Handled = true;
            return;
        }

        if (e.Key is not (System.Windows.Input.Key.Enter or System.Windows.Input.Key.Return)
            || ReferenceEquals(e.OriginalSource, SaveButton) || ReferenceEquals(e.OriginalSource, CancelButton))
            return;

        e.Handled = true;
        // Focus left the answer box (e.g. after clicking Check): Enter still does what it does in the box.
        if (SelectedPage == SettingsPageId.Writing && e.OriginalSource is not System.Windows.Controls.ComboBox)
            WritingPageControl?.HandleEnterOutsideAnswer();
    }

    /// <summary>Today's roadmap session while it runs, otherwise null.</summary>
    public RoadmapSession? RoadmapSession => _roadmapSession;

    public void NavigateTo(SettingsPageId page)
    {
        SelectedPage = page;
        SyncNavigationSelection();
        UpdatePageHeader();
        RenderSelectedPage();
    }

    /// <summary>Ensures lazy-loaded page controls are created on demand when looked up by name.</summary>
    public new object FindName(string name)
    {
        switch (name)
        {
            case nameof(SetupPageControl): EnsurePageLoaded(SettingsPageId.Setup); break;
            case nameof(DisplayPageControl): EnsurePageLoaded(SettingsPageId.Display); break;
            case nameof(ReviewPracticePageControl): EnsurePageLoaded(SettingsPageId.ReviewPractice); break;
            case nameof(PtePageControl): EnsurePageLoaded(SettingsPageId.PteSkills); break;
            case nameof(RoadmapPageControl): EnsurePageLoaded(SettingsPageId.Roadmap); break;
            case nameof(WritingPageControl): EnsurePageLoaded(SettingsPageId.Writing); break;
            case nameof(PteWritingPageControl): EnsurePageLoaded(SettingsPageId.PteWriting); break;
            case nameof(GrammarPageControl): EnsurePageLoaded(SettingsPageId.Grammar); break;
            case nameof(ConversationPageControl): EnsurePageLoaded(SettingsPageId.Conversation); break;
            case nameof(LiveTranscriptPageControl): EnsurePageLoaded(SettingsPageId.LiveTranscript); break;
            case nameof(GeminiPageControl): EnsurePageLoaded(SettingsPageId.Gemini); break;
            case nameof(FlashcardsPageControl): EnsurePageLoaded(SettingsPageId.Flashcards); break;
        }

        return base.FindName(name);
    }

    private void MountLazyPage(Grid section, System.Windows.Controls.UserControl page, string controlName)
    {
        page.Name = controlName;
        RegisterName(controlName, page);
        section.Children.Add(page);
    }

    private void EnsurePageLoaded(SettingsPageId page)
    {
        switch (page)
        {
            case SettingsPageId.Setup:
                if (SetupPageControl is not null || SetupSection is null) return;
                SetupPageControl = new SetupPage();
                MountLazyPage(SetupSection, SetupPageControl, nameof(SetupPageControl));
                SetupPageControl.Initialize(_draft, ShowResult, () => RefreshUi());
                SetupPageControl.SentencePhraser = _sentencePhraser;
                SetupPageControl.AiSplitter = _sentenceSplitter;
                SetupPageControl.StartPracticeRequested += _setupPageStartPracticeHandler;
                SetupPageControl.RefreshFromDraft(_draft);
                break;

            case SettingsPageId.Display:
                if (DisplayPageControl is not null || DisplaySection is null) return;
                DisplayPageControl = new DisplayPage();
                MountLazyPage(DisplaySection, DisplayPageControl, nameof(DisplayPageControl));
                DisplayPageControl.LoadSettings(_draft.Settings);
                DisplayPageControl.DisplayPreferencesChanged += OnDisplayPreferencesChanged;
                DisplayPageControl.FullDisplayPreferencesChanged += OnFullDisplayPreferencesChanged;
                DisplayPageControl.LaunchAtWindowsSignInChanged += OnLaunchAtWindowsSignInChanged;
                DisplayPageControl.TtsPreferencesChanged += OnTtsPreferencesChanged;
                DisplayPageControl.PracticeAudioDelayChanged += OnPracticeAudioDelayChanged;
                DisplayPageControl.PenActionChanged += OnPenActionChanged;
                DisplayPageControl.NativeLanguageChanged += OnNativeLanguageChanged;
                break;

            case SettingsPageId.ReviewPractice:
                if (ReviewPracticePageControl is not null || ReviewPracticeSection is null) return;
                ReviewPracticePageControl = new ReviewPracticePage();
                MountLazyPage(ReviewPracticeSection, ReviewPracticePageControl, nameof(ReviewPracticePageControl));
                ReviewPracticePageControl.PracticeModeChanged += OnPracticeModeChanged;
                ReviewPracticePageControl.Initialize(_draft.Settings, (listId, sentenceId, completed) =>
                {
                    _draft.MarkSentenceCompleted(listId, sentenceId, completed);
                    SetupPageControl?.RefreshFromDraft(_draft);
                });
                break;

            case SettingsPageId.Gemini:
                if (GeminiPageControl is not null || GeminiSection is null) return;
                GeminiPageControl = new GeminiPage();
                MountLazyPage(GeminiSection, GeminiPageControl, nameof(GeminiPageControl));
                GeminiPageControl.LoadState(_apiKeyConfigured);
                GeminiPageControl.LoadRouting(_draft.Settings.AiRouting);
                GeminiPageControl.ClaudeModelInput.Text = _draft.Settings.ClaudeCliModel;
                GeminiPageControl.LoadProviderState(_draft.Settings.AiProvider, _groqKeyConfigured, _claudeKeyConfigured);
                GeminiPageControl.ClearKeyRequested += OnClearKeyRequested;
                GeminiPageControl.ProviderChanged += OnAiProviderChanged;
                GeminiPageControl.ClearProviderKeyRequested += OnClearProviderKeyRequested;
                break;

            case SettingsPageId.Flashcards:
                if (FlashcardsPageControl is not null || FlashcardsSection is null) return;
                FlashcardsPageControl = new FlashcardsPage();
                MountLazyPage(FlashcardsSection, FlashcardsPageControl, nameof(FlashcardsPageControl));
                FlashcardsPageControl.VocabularyChecker = _vocabularyChecker;
                FlashcardsPageControl.LoadSettings(_draft.Settings, OnFlashcardsSettingsChanged, _explainer);
                break;

            case SettingsPageId.LiveTranscript:
                if (LiveTranscriptPageControl is not null || LiveTranscriptSection is null) return;
                LiveTranscriptPageControl = new LiveTranscriptPage();
                MountLazyPage(LiveTranscriptSection, LiveTranscriptPageControl, nameof(LiveTranscriptPageControl));
                LiveTranscriptPageControl.Assistant = _transcriptAssistant;
                LiveTranscriptPageControl.NativeLanguage = () => _draft.Settings.NativeLanguage;
                LiveTranscriptPageControl.TtsPreferences = () => (_draft.Settings.TtsVoice, _draft.Settings.TtsSpeed);
                LiveTranscriptPageControl.AddFlashcardRequested += OnTranscriptFlashcardRequested;
                break;

            case SettingsPageId.Conversation:
                if (ConversationPageControl is not null || ConversationSection is null) return;
                ConversationPageControl = new ConversationPage();
                MountLazyPage(ConversationSection, ConversationPageControl, nameof(ConversationPageControl));
                ConversationPageControl.Assistant = _transcriptAssistant;
                ConversationPageControl.NativeLanguage = () => _draft.Settings.NativeLanguage;
                ConversationPageControl.TtsPreferences = () => (_draft.Settings.TtsVoice, _draft.Settings.TtsSpeed);
                break;

            case SettingsPageId.Writing:
                if (WritingPageControl is not null || WritingSection is null) return;
                WritingPageControl = new WritingPage();
                MountLazyPage(WritingSection, WritingPageControl, nameof(WritingPageControl));
                WritingPageControl.Initialize(_draft, _writingCoach, () => SetupPageControl?.RefreshFromDraft(_draft), _writingHistory);
                WritingPageControl.GrammarTopicRequested += OnGrammarTopicRequested;
                WritingPageControl.GrammarLessonRequested += OnGrammarLessonRequested;
                WritingPageControl.DrillCompleted += OnDrillCompleted;
                WritingPageControl.GuidedCompleted += OnGuidedCompleted;
                break;

            case SettingsPageId.PteWriting:
                if (PteWritingPageControl is not null || PteWritingSection is null) return;
                PteWritingPageControl = new PteWritingPage();
                MountLazyPage(PteWritingSection, PteWritingPageControl, nameof(PteWritingPageControl));
                PteWritingPageControl.Initialize(_draft, _pteWritingCoach, _pteWritingLibrary, _writingHistory);
                PteWritingPageControl.AttemptChecked += OnPteAttemptChecked;
                break;

            case SettingsPageId.Grammar:
                if (GrammarPageControl is not null || GrammarSection is null) return;
                GrammarPageControl = new GrammarPage();
                MountLazyPage(GrammarSection, GrammarPageControl, nameof(GrammarPageControl));
                GrammarPageControl.Initialize(_draft, _grammarLibrary, _writingHistory);
                GrammarPageControl.PracticeRequested += OnGrammarPracticeRequested;
                GrammarPageControl.QuizCompleted += OnQuizCompleted;
                break;

            case SettingsPageId.PteSkills:
                if (PtePageControl is not null || PteSkillsSection is null) return;
                PtePageControl = new PtePage
                {
                    Author = _pteAuthor,
                    Reviewer = _swtReviewer,
                    NativeLanguage = () => _draft.Settings.NativeLanguage,
                    MicBusy = () => LiveTranscriptPageControl?.IsRecording == true || ConversationPageControl?.IsActive == true
                };
                MountLazyPage(PteSkillsSection, PtePageControl, nameof(PtePageControl));
                break;

            case SettingsPageId.Roadmap:
                if (RoadmapPageControl is not null || RoadmapSection is null) return;
                RoadmapPageControl = new RoadmapPage();
                MountLazyPage(RoadmapSection, RoadmapPageControl, nameof(RoadmapPageControl));
                RoadmapPageControl.NativeLanguage = _draft.Settings.NativeLanguage;
                RoadmapPageControl.Initialize(_writingHistory);
                RoadmapPageControl.SwtRequested += () =>
                {
                    NavigateTo(SettingsPageId.PteSkills);
                    PtePageControl?.OpenSwtLibrary();
                };
                RoadmapPageControl.StartSessionRequested += OnStartSessionRequested;
                RoadmapPageControl.TopicRequested += OnGrammarLessonRequested;
                RoadmapPageControl.PracticeRequested += OnRoadmapPracticeRequested;
                break;
        }
    }

    private void RenderSelectedPage()
    {
        EnsurePageLoaded(SelectedPage);

        if (SetupSection is not null)
            SetupSection.Visibility = SelectedPage == SettingsPageId.Setup ? Visibility.Visible : Visibility.Collapsed;
        if (DisplaySection is not null)
            DisplaySection.Visibility = SelectedPage == SettingsPageId.Display ? Visibility.Visible : Visibility.Collapsed;
        if (ReviewPracticeSection is not null)
            ReviewPracticeSection.Visibility = SelectedPage == SettingsPageId.ReviewPractice ? Visibility.Visible : Visibility.Collapsed;
        if (GeminiSection is not null)
            GeminiSection.Visibility = SelectedPage == SettingsPageId.Gemini ? Visibility.Visible : Visibility.Collapsed;
        if (FlashcardsSection is not null)
            FlashcardsSection.Visibility = SelectedPage == SettingsPageId.Flashcards ? Visibility.Visible : Visibility.Collapsed;
        if (WritingSection is not null)
            WritingSection.Visibility = SelectedPage == SettingsPageId.Writing ? Visibility.Visible : Visibility.Collapsed;
        if (GrammarSection is not null)
            GrammarSection.Visibility = SelectedPage == SettingsPageId.Grammar ? Visibility.Visible : Visibility.Collapsed;
        if (ConversationSection is not null)
            ConversationSection.Visibility = SelectedPage == SettingsPageId.Conversation ? Visibility.Visible : Visibility.Collapsed;
        if (LiveTranscriptSection is not null)
            LiveTranscriptSection.Visibility = SelectedPage == SettingsPageId.LiveTranscript ? Visibility.Visible : Visibility.Collapsed;
        if (PteSkillsSection is not null)
            PteSkillsSection.Visibility = SelectedPage == SettingsPageId.PteSkills ? Visibility.Visible : Visibility.Collapsed;
        if (RoadmapSection is not null)
            RoadmapSection.Visibility = SelectedPage == SettingsPageId.Roadmap ? Visibility.Visible : Visibility.Collapsed;
        if (PteWritingSection is not null)
            PteWritingSection.Visibility = SelectedPage == SettingsPageId.PteWriting ? Visibility.Visible : Visibility.Collapsed;

        if (PageScrollViewer is not null)
        {
            // These pages fit the window and scroll their own lists, so their lists can use the full height.
            PageScrollViewer.VerticalScrollBarVisibility = SelectedPage is SettingsPageId.Flashcards or SettingsPageId.Setup
                ? ScrollBarVisibility.Disabled
                : ScrollBarVisibility.Auto;
            PageScrollViewer.ScrollToTop();
        }
    }


    private void SyncNavigationSelection()
    {
        if (SettingsNavigation is null)
            return;

        foreach (ListBoxItem item in SettingsNavigation.Items)
        {
            if (item.Tag is SettingsPageId id && id == SelectedPage)
            {
                if (!item.IsSelected)
                {
                    _isRendering = true;
                    try
                    {
                        SettingsNavigation.SelectedItem = item;
                    }
                    finally
                    {
                        _isRendering = false;
                    }
                }
                break;
            }
        }
    }

    private void SettingsNavigation_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isRendering || SettingsNavigation.SelectedItem is not ListBoxItem item || item.Tag is not SettingsPageId pageId)
            return;

        NavigateTo(pageId);
    }

    private void UpdatePageHeader()
    {
        if (PageTitle is null || PageSubtitle is null)
            return;

        (PageTitle.Text, PageSubtitle.Text) = SelectedPage switch
        {
            SettingsPageId.Setup => ("Sentences", "Manage study lists and sentence practice order"),
            SettingsPageId.Flashcards => ("Flashcards", "Study sentence vocabulary and custom decks"),
            SettingsPageId.Display => ("Display", "Configure floating sentence and flashcard overlay preferences"),
            SettingsPageId.ReviewPractice => ("Practice", "Practice sentences with masked hidden words"),
            SettingsPageId.Gemini => ("AI", "Choose the AI provider and manage API keys"),
            SettingsPageId.Writing => ("Writing", WritingPresentation.WritingSubtitle(_draft?.Settings.NativeLanguage)),
            SettingsPageId.PteWriting => ("PTE Writing", "Write about a situation, get a grammar and tense review, and write it again"),
            SettingsPageId.Grammar => ("Grammar", "Understand the grammar you get wrong, then practice it"),
            SettingsPageId.Conversation => ("Conversation", "Speak English with an AI partner that answers aloud and corrects you"),
            SettingsPageId.LiveTranscript => ("Live Transcript", "Live English captions for meetings — record, then rename or export"),
            SettingsPageId.PteSkills => ("PTE Skills", "Topic Library   /   Read a passage and capture the key ideas"),
            SettingsPageId.Roadmap => ("Roadmap", "Your writing and grammar path, one stage at a time, with a short session each day"),
            _ => ("Settings", string.Empty)
        };
    }

    public SettingsWindow(AppSettings initial, Action<AppSettings> save, ProtectedApiKeyStore? apiKeyStore = null, IVocabularyExplainer? explainer = null, ISentencePhraser? sentencePhraser = null, IWritingCoach? writingCoach = null,
        ProtectedApiKeyStore? groqKeyStore = null, ProtectedApiKeyStore? claudeKeyStore = null, WritingHistoryBook? writingHistory = null,
        GrammarLessonLibrary? grammarLibrary = null, ISentenceSplitter? sentenceSplitter = null,
        IVocabularyChecker? vocabularyChecker = null, IPteWritingCoach? pteWritingCoach = null, PteWritingLibrary? pteWritingLibrary = null, AiTranscriptAssistant? transcriptAssistant = null,
        AiPteAuthor? pteAuthor = null, AiSwtReviewer? swtReviewer = null)
    {
        InitializeComponent();
        DarkTitleBar.Apply(this);
        ApplyTopmost();
        KeyDown += SettingsWindow_KeyDown;
        _draft = new StudyListDraft(initial, save);
        _apiKeyStore = apiKeyStore;
        _explainer = explainer;
        _apiKeyConfigured = initial.GeminiApiKeyConfigured;
        _groqKeyStore = groqKeyStore;
        _claudeKeyStore = claudeKeyStore;
        _groqKeyConfigured = initial.GroqApiKeyConfigured;
        _claudeKeyConfigured = initial.ClaudeApiKeyConfigured;
        _setupPageStartPracticeHandler = OnSetupPageStartPracticeRequested;
        _sentencePhraser = sentencePhraser;
        _sentenceSplitter = sentenceSplitter;
        _writingCoach = writingCoach;
        _grammarLibrary = grammarLibrary;
        _vocabularyChecker = vocabularyChecker;
        _pteWritingCoach = pteWritingCoach ?? new UnavailablePteWritingCoach();
        _pteWritingLibrary = pteWritingLibrary ?? PteWritingLibrary.InMemory();
        _transcriptAssistant = transcriptAssistant;
        _pteAuthor = pteAuthor;
        _swtReviewer = swtReviewer;
        // Both pages read the same notebook so a check on the Writing page updates the Grammar page.
        _writingHistory = writingHistory ?? WritingHistoryBook.InMemory();
        UpdateApiKeyStatus();
        SyncNavigationSelection();
        UpdatePageHeader();
        RenderSelectedPage();
        RefreshUi();
    }

    private void OnPracticeModeChanged(PracticeMode mode) => _draft.SetPracticeMode(mode);

    private void OnFlashcardsSettingsChanged(AppSettings newSettings)
    {
        _draft.UpdateFlashcardSettings(newSettings);
    }

    private void OnDisplayPreferencesChanged(bool showSentence, bool showVocab)
    {
        _draft.SetDisplayPreferences(showSentence, showVocab);
    }

    private void OnFullDisplayPreferencesChanged(bool showSentence, bool showVocab, bool showFloatingFlashcard, string? activeDeckKey)
    {
        _draft.SetDisplayPreferences(showSentence, showVocab, showFloatingFlashcard, activeDeckKey);
    }

    private void OnLaunchAtWindowsSignInChanged(bool enabled)
    {
        if (DisplayPageControl is null) return;
        _draft.SetDisplayPreferences(
            DisplayPageControl.ShowSentenceOverlay,
            DisplayPageControl.ShowVocabularyCards,
            DisplayPageControl.ShowFloatingFlashcard,
            DisplayPageControl.ActiveFlashcardDeckKey,
            enabled);
    }

    private void OnTtsPreferencesChanged(string voice, double speed) =>
        _draft.SetTtsPreferences(voice, speed);

    private void OnPenActionChanged(FloatingPenAction action) => _draft.SetPenAction(action);

    /// <summary>
    /// Shows the new language on the pages that are open. PTE Writing, PTE Skills and Grammar read the draft
    /// when they need it.
    /// </summary>
    private void OnNativeLanguageChanged(string code)
    {
        _draft.SetNativeLanguage(code);
        WritingPageControl?.RefreshFromDraft();
        FlashcardsPageControl?.LoadSettings(_draft.Settings, OnFlashcardsSettingsChanged, _explainer);
        RefreshNativeLanguage();
    }

    private void RefreshNativeLanguage()
    {
        LiveTranscriptPageControl?.RefreshNativeLanguage();
        ConversationPageControl?.RefreshNativeLanguage();
        if (RoadmapPageControl is not null)
            RoadmapPageControl.NativeLanguage = _draft.Settings.NativeLanguage;
        UpdatePageHeader();
        RenderSessionBanner();
    }

    private void OnPracticeAudioDelayChanged(int seconds) =>
        _draft.SetPracticeAudioDelaySeconds(seconds);

    private void OnAiProviderChanged(AiProvider provider) => _draft.SetAiProvider(provider);

    private void OnClearProviderKeyRequested(AiProvider provider)
    {
        if (provider == AiProvider.Groq)
        {
            _groqKeyCleared = true;
            _groqKeyConfigured = false;
        }
        else if (provider == AiProvider.Claude)
        {
            _claudeKeyCleared = true;
            _claudeKeyConfigured = false;
        }

        UpdateApiKeyStatus();
    }

    private void OnClearKeyRequested()
    {
        _apiKeyCleared = true;
        _apiKeyConfigured = false;
        UpdateApiKeyStatus();
    }

    private Task? _pendingClose;
    private bool _allowClose;
    private const string MeetingDeckName = "Meeting words";

    /// <summary>Adds an explained transcript word to the "Meeting words" deck (kept on Save changes).</summary>
    private void OnTranscriptFlashcardRequested(TranscriptExplanation explanation, string sentence)
    {
        try
        {
            var settings = _draft.Settings;
            var deck = settings.CustomFlashcardDecks.FirstOrDefault(d => d.Name == MeetingDeckName);
            if (deck is null)
            {
                settings = FlashcardRules.CreateCustomDeck(settings, MeetingDeckName);
                deck = settings.CustomFlashcardDecks.Last();
            }
            var meaning = $"{explanation.MeaningEnglish} — {explanation.MeaningVietnamese}";
            var example = string.IsNullOrWhiteSpace(sentence) ? explanation.Example : sentence.Trim();
            var validation = FlashcardRules.ValidateCustomCard(explanation.Phrase, explanation.Ipa, meaning, example, deck);
            if (!validation.IsValid)
            {
                LiveTranscriptPageControl?.ShowFlashcardResult(validation.Error ?? "Could not add the card.");
                return;
            }
            settings = FlashcardRules.AddCustomCard(settings, deck.Id, explanation.Phrase, explanation.Ipa, meaning, example);
            _draft.UpdateFlashcardSettings(settings);
            FlashcardsPageControl?.LoadSettings(_draft.Settings, OnFlashcardsSettingsChanged, _explainer);
            LiveTranscriptPageControl?.ShowFlashcardResult($"Added “{explanation.Phrase}” to the “{MeetingDeckName}” deck — press Save changes to keep it.");
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            LiveTranscriptPageControl?.ShowFlashcardResult($"Could not add the card: {ex.Message}");
        }
    }


    /// <summary>While recording, hold the close until capture is stopped and the transcript is saved.</summary>
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        base.OnClosing(e);
        if (e.Cancel || _allowClose)
            return;
        PtePageControl?.StopRetell();
        if (_pendingClose is null && LiveTranscriptPageControl?.IsRecording != true && ConversationPageControl?.IsActive != true)
            return;

        // StopAsync can complete inline. WPF must finish this cancelled close before we retry.
        e.Cancel = true;
        _pendingClose ??= Dispatcher.InvokeAsync(StopAndCloseAsync).Task.Unwrap();
    }

    internal Task CloseForExitAsync()
    {
        if (_pendingClose is null)
            Close();
        return _pendingClose ?? Task.CompletedTask;
    }

    private async Task StopAndCloseAsync()
    {
        IsEnabled = false;
        if (LiveTranscriptPageControl is not null)
        {
            try { await LiveTranscriptPageControl.ShutdownAsync(); }
            catch (Exception ex) { System.Diagnostics.Trace.TraceError(ex.ToString()); }
        }
        if (ConversationPageControl is not null)
        {
            try { await ConversationPageControl.ShutdownAsync(); }
            catch (Exception ex) { System.Diagnostics.Trace.TraceError(ex.ToString()); }
        }
        _allowClose = true;
        if (!Dispatcher.HasShutdownStarted && IsLoaded)
            Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        KeyDown -= SettingsWindow_KeyDown;
        if (SetupPageControl is not null)
        {
            SetupPageControl.StartPracticeRequested -= _setupPageStartPracticeHandler;
        }
        if (DisplayPageControl is not null)
        {
            DisplayPageControl.DisplayPreferencesChanged -= OnDisplayPreferencesChanged;
            DisplayPageControl.FullDisplayPreferencesChanged -= OnFullDisplayPreferencesChanged;
            DisplayPageControl.LaunchAtWindowsSignInChanged -= OnLaunchAtWindowsSignInChanged;
            DisplayPageControl.TtsPreferencesChanged -= OnTtsPreferencesChanged;
            DisplayPageControl.PracticeAudioDelayChanged -= OnPracticeAudioDelayChanged;
            DisplayPageControl.PenActionChanged -= OnPenActionChanged;
            DisplayPageControl.NativeLanguageChanged -= OnNativeLanguageChanged;
        }
        if (GeminiPageControl is not null)
        {
            GeminiPageControl.ClearKeyRequested -= OnClearKeyRequested;
            GeminiPageControl.ProviderChanged -= OnAiProviderChanged;
            GeminiPageControl.ClearProviderKeyRequested -= OnClearProviderKeyRequested;
        }
        // Normally already stopped in OnClosing; this is a safety net (idempotent).
        _ = LiveTranscriptPageControl?.ShutdownAsync();
        _ = ConversationPageControl?.ShutdownAsync();
        if (LiveTranscriptPageControl is not null)
            LiveTranscriptPageControl.AddFlashcardRequested -= OnTranscriptFlashcardRequested;
        if (ReviewPracticePageControl is not null)
        {
            ReviewPracticePageControl.PracticeModeChanged -= OnPracticeModeChanged;
            ReviewPracticePageControl.Dispose();
        }
        FlashcardsPageControl?.Dispose();
        if (WritingPageControl is not null)
        {
            WritingPageControl.GrammarTopicRequested -= OnGrammarTopicRequested;
            WritingPageControl.GrammarLessonRequested -= OnGrammarLessonRequested;
            WritingPageControl.DrillCompleted -= OnDrillCompleted;
            WritingPageControl.GuidedCompleted -= OnGuidedCompleted;
            WritingPageControl.Dispose();
        }
        if (PteWritingPageControl is not null)
        {
            PteWritingPageControl.AttemptChecked -= OnPteAttemptChecked;
            PteWritingPageControl.Dispose();
        }
        if (GrammarPageControl is not null)
        {
            GrammarPageControl.PracticeRequested -= OnGrammarPracticeRequested;
            GrammarPageControl.QuizCompleted -= OnQuizCompleted;
            GrammarPageControl.Dispose();
        }
        if (RoadmapPageControl is not null)
        {
            RoadmapPageControl.StartSessionRequested -= OnStartSessionRequested;
            RoadmapPageControl.TopicRequested -= OnGrammarLessonRequested;
            RoadmapPageControl.PracticeRequested -= OnRoadmapPracticeRequested;
            RoadmapPageControl.Dispose();
        }
        if (_roadmapSession is not null)
            _roadmapSession.Changed -= RenderSessionBanner;
    }

    /// <summary>Opens the Grammar page at the lesson for <paramref name="topicKey"/>.</summary>
    public void OpenGrammarTopic(string topicKey)
    {
        NavigateTo(SettingsPageId.Grammar);
        _ = GrammarPageControl?.OpenTopicAsync(topicKey);
    }

    private void OnGrammarTopicRequested(string topicKey) => OpenGrammarTopic(topicKey);

    private void OnGrammarLessonRequested(GrammarTopic topic)
    {
        NavigateTo(SettingsPageId.Grammar);
        _ = GrammarPageControl?.OpenTopicAsync(topic);
    }

    private void OnGrammarPracticeRequested(GrammarTopic topic)
    {
        // During today's session a drill of a planned topic uses the stage's exercise.
        var planned = _roadmapSession?.Steps.FirstOrDefault(step => step.Kind == RoadmapStepKind.Drill && step.Topic?.Key == topic.Key);
        NavigateTo(SettingsPageId.Writing);
        _ = WritingPageControl?.StartDrillAsync(topic, planned?.Practice);
    }

    // ---- Roadmap session ------------------------------------------------------------------------

    /// <summary>Starts today's roadmap session, or resumes the one that is running.</summary>
    public void StartRoadmapSession()
    {
        if (_roadmapSession is { IsFinished: false })
        {
            RunCurrentStep();
            return;
        }

        var plan = _writingHistory.TodayPlan();
        if (plan.Count == 0)
            return;

        _roadmapSession = new RoadmapSession(_writingHistory.CurrentRoadmapStage(), plan, _writingHistory.Now);
        _roadmapSession.Changed += RenderSessionBanner;
        EnsurePageLoaded(SettingsPageId.Roadmap);
        RoadmapPageControl?.HideSummary();
        if (RoadmapPageControl is not null)
            RoadmapPageControl.IsSessionActive = true;
        RunCurrentStep();
    }

    /// <summary>Moves to the next step of today's session, or finishes it after the last step.</summary>
    public void NextRoadmapStep()
    {
        if (_roadmapSession is not { IsFinished: false } session)
            return;

        var left = session.Current;
        var leftDone = session.IsCurrentDone;
        if (!session.Advance())
        {
            FinishRoadmapSession();
            return;
        }

        // A skipped writing step should not keep counting sentences on the Writing page.
        if (!leftDone && left.Kind != RoadmapStepKind.Learn)
            WritingPageControl?.EndDrill();
        RunCurrentStep();
    }

    /// <summary>Ends today's session and shows its summary on the Roadmap page.</summary>
    public void FinishRoadmapSession()
    {
        if (_roadmapSession is not { } session)
            return;

        session.Changed -= RenderSessionBanner;
        session.Finish();
        _roadmapSession = null;
        EnsurePageLoaded(SettingsPageId.Roadmap);
        if (RoadmapPageControl is not null)
        {
            RoadmapPageControl.IsSessionActive = false;
            RoadmapPageControl.ShowSummary(session.Summarize(_writingHistory.Current, _writingHistory.Now));
        }
        RenderSessionBanner();
        NavigateTo(SettingsPageId.Roadmap);
    }

    /// <summary>Opens the page of the current step and starts it, unless it is done or already running.</summary>
    private void RunCurrentStep()
    {
        if (_roadmapSession is not { IsFinished: false } session)
            return;

        var step = session.Current;
        RenderSessionBanner();
        var isPteApply = step.Kind == RoadmapStepKind.Apply && step.Practice.Mode == WritingPracticeMode.PteWriting;
        NavigateTo(step.Kind == RoadmapStepKind.Learn ? SettingsPageId.Grammar : isPteApply ? SettingsPageId.PteWriting : SettingsPageId.Writing);

        var running = isPteApply
            ? PteWritingPageControl?.Session is { State: PteWritingState.Generating or PteWritingState.Writing or PteWritingState.Reviewing } pte
                && (pte.Task?.Level ?? PteWritingPageControl.SelectedLevel) == step.Practice.Level
            : step.Kind switch
        {
            RoadmapStepKind.Learn => GrammarPageControl is not null && GrammarPageControl.CurrentTopic?.Key == step.Topic?.Key && GrammarPageControl.IsLessonOpen,
            RoadmapStepKind.Drill => WritingPageControl?.Drill is { IsComplete: false } drill && drill.Topic.Key == step.Topic?.Key,
            _ => WritingPageControl?.Guided is { IsComplete: false } run && run.Kind == step.Kind
        };

        if (session.IsCurrentDone || running)
            return;

        switch (step.Kind)
        {
            case RoadmapStepKind.Learn when step.Topic is not null:
                _ = GrammarPageControl?.OpenTopicAsync(step.Topic);
                break;
            case RoadmapStepKind.Drill when step.Topic is not null:
                _ = WritingPageControl?.StartDrillAsync(step.Topic, step.Practice);
                break;
            case RoadmapStepKind.Review or RoadmapStepKind.Apply:
                if (isPteApply)
                {
                    _ = PteWritingPageControl?.StartRoadmapAsync(step.Practice.Level);
                    break;
                }
                _ = WritingPageControl?.StartGuidedAsync(GuidedPractice.ForStep(step));
                break;
        }
    }

    private void RenderSessionBanner()
    {
        if (SessionBanner is null)
            return;

        if (_roadmapSession is not { IsFinished: false } session)
        {
            SessionBanner.Visibility = Visibility.Collapsed;
            return;
        }

        SessionBanner.Visibility = Visibility.Visible;
        SessionGlyph.Text = RoadmapPresentation.StepGlyph(session.Current.Kind);
        SessionBannerText.Text = RoadmapPresentation.BannerText(session, _draft.Settings.NativeLanguage);
        SessionNextButton.Content = RoadmapPresentation.NextButtonText(session);
        // The next step stands out once the current one is done.
        if (session.IsCurrentDone)
            SessionNextButton.ClearValue(StyleProperty);
        else
            SessionNextButton.Style = (Style)FindResource("SecondaryButton");
    }

    private void OnStartSessionRequested() => StartRoadmapSession();

    private void OnDrillCompleted(GrammarDrill drill) => _roadmapSession?.Complete(RoadmapStepKind.Drill, drill.Topic.Key);

    private void OnGuidedCompleted(GuidedPractice run) => _roadmapSession?.Complete(run.Kind, run.Topic?.Key);

    /// <summary>The Learn step is done when its quick check is passed; a failed one can be tried again from the lesson.</summary>
    private void OnQuizCompleted(GrammarTopic topic, int correct, int total)
    {
        if (new GrammarQuizResult(DateTimeOffset.MinValue, topic.Key, correct, total).IsPass)
            _roadmapSession?.Complete(RoadmapStepKind.Learn, topic.Key);
    }

    private void OnRoadmapPracticeRequested(RoadmapStage stage, RoadmapPractice practice)
    {
        if (practice.Mode == WritingPracticeMode.PteWriting)
        {
            NavigateTo(SettingsPageId.PteWriting);
            _ = PteWritingPageControl?.StartRoadmapAsync(practice.Level);
            return;
        }
        NavigateTo(SettingsPageId.Writing);
        _ = WritingPageControl?.StartGuidedAsync(new GuidedPractice(
            $"Stage {stage.Number} practice",
            practice,
            RoadmapRules.ApplySentences));
    }

    private void OnPteAttemptChecked(PteAttempt attempt)
    {
        if (_roadmapSession is { IsFinished: false, Current.Kind: RoadmapStepKind.Apply, Current.Practice.Mode: WritingPracticeMode.PteWriting } session)
            session.Complete(RoadmapStepKind.Apply, session.Current.Topic?.Key);
    }

    private sealed class UnavailablePteWritingCoach : IPteWritingCoach
    {
        public Task<PteTask> GenerateAsync(PteGenerateRequest request, CancellationToken cancellationToken = default) =>
            Task.FromException<PteTask>(new InvalidOperationException("PTE Writing AI is not configured."));

        public Task<PteReview> ReviewAsync(PteTask task, string text, WritingExplanationLanguage language, CancellationToken cancellationToken = default,
            string nativeLanguage = MeaningLanguages.Vietnamese) =>
            Task.FromException<PteReview>(new InvalidOperationException("PTE Writing AI is not configured."));
    }

    private void SessionNextButton_Click(object sender, RoutedEventArgs e) => NextRoadmapStep();

    private void SessionEndButton_Click(object sender, RoutedEventArgs e) => FinishRoadmapSession();

    private void SessionRoadmapButton_Click(object sender, RoutedEventArgs e) => NavigateTo(SettingsPageId.Roadmap);

    private void NewListButton_Click(object sender, RoutedEventArgs e)
    {
        if (!TryUpdateSelectedList())
            return;

        _draft.CreateList();
        RefreshUi();
    }

    private void StudyListList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
    }

    private void MakeActiveButton_Click(object sender, RoutedEventArgs e)
    {
        if (!TryUpdateSelectedList())
            return;

        _draft.MakeSelectedListActive();
        RefreshUi();
    }

    private void DeleteListButton_Click(object sender, RoutedEventArgs e)
    {
        if (!TryUpdateSelectedList())
            return;

        if (System.Windows.MessageBox.Show(this, $"Delete '{_draft.SelectedList.Name}'?", "Delete study list", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        ShowResult(_draft.DeleteSelectedList());
        RefreshUi();
    }

    private void SentenceList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
    }

    private void AddSentenceButton_Click(object sender, RoutedEventArgs e)
    {
        if (!TryUpdateSelectedList())
            return;

        var sentenceInput = SetupPageControl?.FindName("SentenceInput") as TextBox;
        var result = _draft.AddSentence(sentenceInput?.Text ?? string.Empty);
        ShowResult(result);
        if (result.IsValid)
            RefreshUi();
    }

    private void UpdateSentenceButton_Click(object sender, RoutedEventArgs e)
    {
        if (!TryUpdateSelectedList())
            return;

        var sentenceInput = SetupPageControl?.FindName("SentenceInput") as TextBox;
        var result = _draft.UpdateSelectedSentence(sentenceInput?.Text ?? string.Empty);
        ShowResult(result);
        if (result.IsValid)
            RefreshUi();
    }

    private void DeleteSentenceButton_Click(object sender, RoutedEventArgs e)
    {
        if (!TryUpdateSelectedList())
            return;

        _draft.DeleteSelectedSentence();
        ValidationMessage.Text = string.Empty;
        RefreshUi();
    }

    private void ClearApiKeyButton_Click(object sender, RoutedEventArgs e)
    {
        GeminiPageControl?.ClearApiKey();
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (!TryUpdateSelectedList())
            return;

        // Validate first: a Save that fails must not have changed the stored keys already.
        var validation = _draft.Validate();
        if (!validation.IsValid)
        {
            ShowResult(validation);
            return;
        }

        if (GeminiPageControl is not null)
        {
            var newKey = GeminiPageControl.CurrentKey;
            if (!string.IsNullOrEmpty(newKey))
            {
                _apiKeyStore?.Save(newKey);
                _apiKeyConfigured = true;
            }
            else if (_apiKeyCleared)
            {
                _apiKeyStore?.Clear();
                _apiKeyConfigured = false;
            }

            _draft.SetApiKeyConfigured(_apiKeyConfigured);
            _groqKeyConfigured = SaveProviderKey(_groqKeyStore, GeminiPageControl.CurrentGroqKey, _groqKeyCleared, _groqKeyConfigured);
            _claudeKeyConfigured = SaveProviderKey(_claudeKeyStore, GeminiPageControl.CurrentClaudeKey, _claudeKeyCleared, _claudeKeyConfigured);
            _draft.SetProviderKeyConfigured(AiProvider.Groq, _groqKeyConfigured);
            _draft.SetProviderKeyConfigured(AiProvider.Claude, _claudeKeyConfigured);
            _draft.SetAiProvider(GeminiPageControl.SelectedProvider);
            _draft.SetAiRouting(GeminiPageControl.Routing);
            _draft.SetClaudeCliModel(GeminiPageControl.ClaudeModelInput.Text);
        }
        if (DisplayPageControl is not null)
        {
            _draft.SetDisplayPreferences(
                DisplayPageControl.ShowSentenceOverlay,
                DisplayPageControl.ShowVocabularyCards,
                DisplayPageControl.ShowFloatingFlashcard,
                DisplayPageControl.ActiveFlashcardDeckKey,
                DisplayPageControl.LaunchAtWindowsSignIn);
            _draft.SetTtsPreferences(
                DisplayPageControl.TtsVoice,
                DisplayPageControl.TtsSpeed);
            _draft.SetPracticeAudioDelaySeconds(DisplayPageControl.PracticeAudioDelaySeconds);
            _draft.SetPenAction(DisplayPageControl.PenAction);
            _draft.SetNativeLanguage(DisplayPageControl.NativeLanguage);
        }
        var result = _draft.Save();
        ShowResult(result);
        if (result.IsValid)
            Close();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        _draft.Cancel();
        Close();
    }

    /// <summary>Saves a typed key, clears a key the user removed, and returns whether a key is now stored.</summary>
    private static bool SaveProviderKey(ProtectedApiKeyStore? store, string? typedKey, bool cleared, bool configured)
    {
        if (!string.IsNullOrEmpty(typedKey))
        {
            store?.Save(typedKey);
            return true;
        }

        if (cleared)
        {
            store?.Clear();
            return false;
        }

        return configured;
    }

    private void UpdateApiKeyStatus()
    {
        GeminiPageControl?.LoadState(_apiKeyConfigured);
        GeminiPageControl?.LoadProviderState(_draft.Settings.AiProvider, _groqKeyConfigured, _claudeKeyConfigured);
    }

    private bool TryUpdateSelectedList()
    {
        if (SetupPageControl is null)
            return true;

        return SetupPageControl.TryCommitListEditsInternal().IsValid;
    }

    private void RefreshUi()
    {
        _isRendering = true;
        try
        {
            SetupPageControl?.RefreshFromDraft(_draft);
            // Writing options can change from the floating window while Settings is open.
            WritingPageControl?.RefreshFromDraft();
            DisplayPageControl?.LoadSettings(_draft.Settings);
            GeminiPageControl?.LoadState(_apiKeyConfigured);
            GeminiPageControl?.LoadProviderState(_draft.Settings.AiProvider, _groqKeyConfigured, _claudeKeyConfigured);
            FlashcardsPageControl?.LoadSettings(_draft.Settings, OnFlashcardsSettingsChanged, _explainer);
            RefreshNativeLanguage();
        }
        finally
        {
            _isRendering = false;
        }
    }

    public void UpdateSettingsFromApp(AppSettings newSettings)
    {
        _draft.UpdateSettingsFromApp(newSettings);
        RefreshUi();
    }

    public void OpenFlashcards(string? deckKey = null)
    {
        NavigateTo(SettingsPageId.Flashcards);
        if (!string.IsNullOrEmpty(deckKey))
        {
            FlashcardsPageControl?.SelectDeck(deckKey);
        }
    }

    private void ShowResult(PteFloatingSentence.Core.ValidationResult result) => ValidationMessage.Text = result.IsValid ? string.Empty : result.Error;

    private void OnSetupPageStartPracticeRequested(object? sender, Guid listId)
    {
        var res = SetupPageControl?.CommitListEdits?.Invoke() ?? new PteFloatingSentence.Core.ValidationResult(true, null);
        if (!res.IsValid)
        {
            ShowResult(res);
            return;
        }

        StartPracticeRequested?.Invoke(this, listId);
        Close();
    }
}
