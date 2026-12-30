using System.Configuration;
using System.Data;
using System.Security.Principal;
using System.Windows;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : System.Windows.Application
{
    private readonly JsonSettingsStore _settingsStore = new();
    private readonly SettingsPersistenceQueue _persistenceQueue;
    private readonly ProtectedApiKeyStore _apiKeyStore = new();
    private readonly ProtectedApiKeyStore _groqKeyStore = new(fileName: ProtectedApiKeyStore.GroqFileName);
    private readonly ProtectedApiKeyStore _claudeKeyStore = new(fileName: ProtectedApiKeyStore.ClaudeFileName);
    private readonly List<IDisposable> _aiClients = [];
    private SwitchingJsonClient? _aiClient;
    private AiVocabularyExplainer? _explainer;
    private AiSentencePhraser? _sentencePhraser;
    private AiSentenceSplitter? _sentenceSplitter;
    private AiVocabularyChecker? _vocabularyChecker;
    private AiWritingCoach? _writingCoach;
    private AiPteWritingCoach? _pteWritingCoach;
    private readonly WritingHistoryBook _writingHistory = new(new JsonWritingHistoryStore());
    private readonly PteWritingLibrary _pteWritingLibrary = new(new JsonPteWritingStore());
    private GrammarLessonLibrary? _grammarLibrary;
    private VocabularyWorkflow? _vocabularyWorkflow;
    private Core.AppSettings _settings = Core.AppSettings.Default;
    private FloatingWindow? _floatingWindow;
    private DisplayController? _displayController;
    private SettingsWindow? _settingsWindow;
    private readonly WindowsStartupRegistration _startupRegistration = new();
    private SingleInstanceGuard? _singleInstanceGuard;
    private bool _isShuttingDown;

    private static readonly TimeSpan LessonTimeout = TimeSpan.FromSeconds(90);
    private static readonly TimeSpan LessonAttemptTimeout = TimeSpan.FromSeconds(45);

    public App()
    {
        _persistenceQueue = new(_settingsStore.SaveAsync);
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        if (!SingleInstanceGuard.TryAcquire(GetSingleInstanceName(), out _singleInstanceGuard))
        {
            Shutdown();
            return;
        }

        base.OnStartup(e);

        _settings = await _settingsStore.LoadAsync();
        try { PteStore.Default().RecoverExpired(TimeProvider.System); }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            System.Diagnostics.Trace.TraceWarning($"SWT recovery will retry in Settings: {ex.Message}");
        }
        ReconcileStartupRegistration();
        var displays = Core.DisplayProjection.PrimaryFirst(System.Windows.Forms.Screen.AllScreens
            .Select(screen => (
                new Core.DisplayBounds(
                    screen.WorkingArea.Left,
                    screen.WorkingArea.Top,
                    screen.WorkingArea.Right,
                    screen.WorkingArea.Bottom),
                screen.Primary)));
        var position = Core.WindowPlacementNormalizer.Normalize(_settings, displays);
        _settings = _settings with { Left = position.Left, Top = position.Top };

        var gemini = new GeminiJsonClient(() => _apiKeyStore.Load());
        var groq = OpenAiCompatibleJsonClient.ForGroq(() => _groqKeyStore.Load());
        var claude = new AnthropicJsonClient(() => _claudeKeyStore.Load());
        var claudeCli = new CliJsonClient(Core.AiProvider.ClaudeCli, () => _settings.ClaudeCliModel);
        var kiroCli = new CliJsonClient(Core.AiProvider.KiroCli);
        _aiClients.AddRange([gemini, groq, claude, claudeCli, kiroCli]);
        _aiClient = new SwitchingJsonClient(() => _settings.AiProvider, new Dictionary<Core.AiProvider, IJsonLlmClient>
        {
            [Core.AiProvider.Gemini] = gemini,
            [Core.AiProvider.Groq] = groq,
            [Core.AiProvider.Claude] = claude,
            [Core.AiProvider.ClaudeCli] = claudeCli,
            [Core.AiProvider.KiroCli] = kiroCli
        }, () => _settings);
        _explainer = new AiVocabularyExplainer(_aiClient);
        _sentencePhraser = new AiSentencePhraser(_aiClient);
        _sentenceSplitter = new AiSentenceSplitter(_aiClient);
        _vocabularyChecker = new AiVocabularyChecker(_aiClient);
        _writingCoach = new AiWritingCoach(_aiClient);
        _pteWritingCoach = new AiPteWritingCoach(_aiClient);

        // Lessons are long answers: give them their own clients with more time per request.
        var lessonGemini = new GeminiJsonClient(() => _apiKeyStore.Load(), timeout: LessonTimeout, attemptTimeout: LessonAttemptTimeout);
        var lessonGroq = OpenAiCompatibleJsonClient.ForGroq(() => _groqKeyStore.Load(), timeout: LessonTimeout, attemptTimeout: LessonAttemptTimeout);
        var lessonClaude = new AnthropicJsonClient(() => _claudeKeyStore.Load(), timeout: LessonTimeout, attemptTimeout: LessonAttemptTimeout);
        _aiClients.AddRange([lessonGemini, lessonGroq, lessonClaude]);
        var lessonClient = new SwitchingJsonClient(() => _settings.AiProvider, new Dictionary<Core.AiProvider, IJsonLlmClient>
        {
            [Core.AiProvider.Gemini] = lessonGemini,
            [Core.AiProvider.Groq] = lessonGroq,
            [Core.AiProvider.Claude] = lessonClaude,
            [Core.AiProvider.ClaudeCli] = claudeCli,
            [Core.AiProvider.KiroCli] = kiroCli
        }, () => _settings);
        _grammarLibrary = new GrammarLessonLibrary(new AiGrammarTutor(lessonClient), new JsonGrammarLessonStore());
        _vocabularyWorkflow = new VocabularyWorkflow(_explainer, () => _settings, SaveSettings);

        _floatingWindow = new FloatingWindow { Left = position.Left, Top = position.Top };
        _displayController = new DisplayController(_floatingWindow);
        _displayController.ShowSettingsRequested += (_, _) => OpenSettings();
        _displayController.OpenFlashcardsRequested += (_, _) => OpenSettings(SettingsPageId.Flashcards);
        _displayController.FlashcardRated += (_, args) =>
        {
            if (_isShuttingDown) return;
            _settings = Core.FlashcardRules.ApplyRating(_settings, args.CardKey, args.Rating, DateTimeOffset.UtcNow);
            _displayController.Apply(_settings);
            PersistSettings();
            _settingsWindow?.UpdateSettingsFromApp(_settings);
        };
        _displayController.CardMarkedDone += (_, cardKey) =>
        {
            if (_isShuttingDown) return;
            SaveSettings(Core.FlashcardRules.SetMarkedDone(_settings, cardKey, true, DateTimeOffset.UtcNow));
        };
        _displayController.HideFlashcardRequested += (_, _) =>
        {
            if (_isShuttingDown) return;
            _settings = _settings with { ShowFloatingFlashcard = false };
            _displayController.Apply(_settings);
            PersistSettings();
        };
        _displayController.RestoreOverlayRequested += (_, _) =>
        {
            if (_isShuttingDown) return;
            _settings = _settings with { ShowSentenceOverlay = true };
            _displayController.Apply(_settings);
            PersistSettings();
        };

        _floatingWindow.WritingCoach = _writingCoach;
        _floatingWindow.WritingHistory = _writingHistory;
        _floatingWindow.GrammarTopicRequested += (_, topicKey) =>
        {
            if (_isShuttingDown) return;
            OpenSettings(SettingsPageId.Grammar);
            _settingsWindow?.OpenGrammarTopic(topicKey);
        };
        _floatingWindow.WritingPreferencesChanged += (_, updated) =>
        {
            if (_isShuttingDown) return;
            _settings = Core.WritingTopicRules.CopyPreferences(_settings, updated);
            _settingsWindow?.UpdateSettingsFromApp(_settings);
            PersistSettings();
        };
        _floatingWindow.SaveWritingSentence = text =>
        {
            if (_isShuttingDown) return new Core.ValidationResult(false, "The app is closing.");
            var draft = new StudyListDraft(_settings, SaveSettings);
            var result = draft.AddSentenceToList(Core.StudyListRules.ActiveList(_settings).Id, text);
            return result.IsValid ? draft.Save() : result;
        };
        _floatingWindow.DailyPlanRequested += (_, _) => OpenSettings(SettingsPageId.DailyPlan);
        _floatingWindow.SettingsRequested += (_, _) => OpenSettings();
        _floatingWindow.ExitRequested += async (_, _) => await ShutdownAsync();
        _floatingWindow.PreviousRequested += (_, _) => NavigateCurrentSentence(-1);
        _floatingWindow.NextRequested += (_, _) => NavigateCurrentSentence(1);
        _floatingWindow.PositionChanged += FloatingWindow_PositionChanged;
        _floatingWindow.SentenceCompleted += (_, args) =>
        {
            if (_isShuttingDown) return;
            _settings = Core.StudyListRules.MarkSentenceCompleted(_settings, args.ListId, args.SentenceId, args.Completed);
            PersistSettings();
        };
        _floatingWindow.VocabularySelected += async (_, selection) =>
        {
            if (_isShuttingDown) return;
            var activeList = Core.StudyListRules.ActiveList(_settings);
            if (activeList.Sentences.Count > 0 && _vocabularyWorkflow is not null)
            {
                var currentSentence = activeList.Sentences[activeList.CurrentSentenceIndex];
                var existing = Core.VocabularyRules.FindEquivalent(currentSentence.Vocabulary, selection);
                if (existing is not null)
                {
                    if (existing.IsHidden)
                    {
                        _vocabularyWorkflow.SetHidden(currentSentence.Id, existing.Id, false);
                    }

                    _floatingWindow.FocusVocabularyItem(existing.Id);
                    return;
                }

                await _vocabularyWorkflow.AddAsync(currentSentence, selection);
            }
        };
        _floatingWindow.VocabularyClicked += (_, itemId) =>
        {
            if (_isShuttingDown) return;
            var activeList = Core.StudyListRules.ActiveList(_settings);
            if (activeList.Sentences.Count > 0 && _vocabularyWorkflow is not null)
            {
                var currentSentence = activeList.Sentences[activeList.CurrentSentenceIndex];
                var item = currentSentence.Vocabulary.FirstOrDefault(v => v.Id == itemId);
                if (item is not null && item.IsHidden)
                {
                    _vocabularyWorkflow.SetHidden(currentSentence.Id, itemId, false);
                }

                _floatingWindow.FocusVocabularyItem(itemId);
            }
        };
        _floatingWindow.HideVocabularyRequested += (_, args) =>
        {
            if (_isShuttingDown) return;
            _vocabularyWorkflow?.SetHidden(args.SentenceId, args.ItemId, true);
        };
        _floatingWindow.RetryVocabularyRequested += async (_, args) =>
        {
            if (_isShuttingDown) return;
            if (_vocabularyWorkflow is not null)
                await _vocabularyWorkflow.RetryAsync(args.SentenceId, args.ItemId);
        };
        _floatingWindow.DeleteVocabularyRequested += (_, args) =>
        {
            if (_isShuttingDown) return;
            _vocabularyWorkflow?.Delete(args.SentenceId, args.ItemId);
        };

        _displayController.Apply(_settings);

    }

    private void OpenSettings(SettingsPageId page = SettingsPageId.Setup)
    {
        if (_settingsWindow is not null)
        {
            // Settings opens maximized; a minimized window comes back at the size it had before.
            if (_settingsWindow.WindowState == WindowState.Minimized)
            {
                _settingsWindow.WindowState = _settingsWindow.RestoreState;
            }
            _settingsWindow.UpdateSettingsFromApp(_settings);
            _settingsWindow.NavigateTo(page);
            _settingsWindow.Activate();
            return;
        }

        var sessionPath = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(_settingsStore.FilePath)!, "daily-session.v1.json");
        var daily = new DailySessionController(new(sessionPath), () => _settings,
            state => { SaveSettings(state); return _persistenceQueue.FlushCheckedAsync(); }, _writingHistory);
        _settingsWindow = new SettingsWindow(_settings, SaveSettings, _apiKeyStore, _explainer, _sentencePhraser, _writingCoach, _groqKeyStore, _claudeKeyStore, _writingHistory, _grammarLibrary, _sentenceSplitter, _vocabularyChecker, _pteWritingCoach, _pteWritingLibrary, _aiClient is null ? null : new AiTranscriptAssistant(_aiClient),
            _aiClient is null ? null : new AiPteAuthor(_aiClient), _aiClient is null ? null : new AiSwtReviewer(_aiClient), daily);
        void OnStartPractice(object? sender, Guid listId) => _floatingWindow?.StartPractice(listId);
        _settingsWindow.StartPracticeRequested += OnStartPractice;
        _settingsWindow.Closed += (_, _) =>
        {
            if (_settingsWindow is not null)
            {
                _settingsWindow.StartPracticeRequested -= OnStartPractice;
            }
            _settingsWindow = null;
        };
        _settingsWindow.NavigateTo(page);
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    private void FloatingWindow_PositionChanged(object? sender, (double Left, double Top) position)
    {
        _settings = _settings with { Left = position.Left, Top = position.Top };
        PersistSettings();
    }

    private void NavigateCurrentSentence(int direction)
    {
        _settings = Core.StudyListRules.MoveCurrentSentence(_settings, direction);
        _floatingWindow?.ApplySettings(_settings);
        PersistSettings();
    }

    private void SaveSettings(Core.AppSettings settings)
    {
        _settings = Core.SettingsUpdateMerger.MergeEditableFields(_settings, settings);
        ReconcileStartupRegistration();
        _displayController?.Apply(_settings);
        _settingsWindow?.UpdateSettingsFromApp(_settings);
        PersistSettings();
    }

    private void PersistSettings()
    {
        if (!_isShuttingDown)
            _persistenceQueue.Queue(_settings);
    }

    private async Task ShutdownAsync()
    {
        if (_isShuttingDown)
            return;

        _isShuttingDown = true;
        if (_settingsWindow is { } settingsWindow)
            await settingsWindow.CloseForExitAsync();
        _settingsWindow = null;
        _displayController?.Dispose();
        _vocabularyWorkflow?.Dispose();
        await _persistenceQueue.FlushAsync();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        foreach (var client in _aiClients)
            client.Dispose();
        _singleInstanceGuard?.Dispose();
        _singleInstanceGuard = null;
        base.OnExit(e);
    }

    private void ReconcileStartupRegistration()
    {
        _startupRegistration.Reconcile(
            _settings.LaunchAtWindowsSignIn,
            Environment.ProcessPath ?? string.Empty);
    }

    private static string GetSingleInstanceName()
    {
        var userIdentifier = WindowsIdentity.GetCurrent().User?.Value ?? Environment.UserName;
        return $"Local\\EnglishFloating.{userIdentifier}";
    }
}
