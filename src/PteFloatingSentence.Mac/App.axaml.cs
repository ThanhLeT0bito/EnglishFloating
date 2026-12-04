using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using PteFloatingSentence.Mac.Infrastructure;
using PteFloatingSentence.Windows.Infrastructure;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows;

namespace PteFloatingSentence.Mac;

public partial class App : Application
{
    private readonly MacSettingsStore _store = new();
    private readonly MacKeychainApiKeyStore _keyStore = new();
    private readonly MacLoginItemRegistration _loginItems = new();
    private SettingsPersistenceQueue? _saveQueue;
    private SwitchingJsonClient? _llm;
    private IDisposable[] _clientList = [];
    private readonly MacKeychainApiKeyStore _groqKeyStore = new(account: MacKeychainApiKeyStore.GroqAccount);
    private readonly MacKeychainApiKeyStore _claudeKeyStore = new(account: MacKeychainApiKeyStore.ClaudeAccount);
    private SentenceAudioPlayback? _audio;
    private PteWritingLibrary? _pteLibrary;
    private WritingHistoryBook? _writingHistory;
    private AiPteWritingCoach? _pteCoach;
    private PteWritingSettingsPage? _pteWritingPage;
    private GrammarLessonLibrary? _grammarLibrary;
    private AiGrammarTutor? _grammarTutor;
    private GrammarSettingsPage? _grammarPage;
    private RoadmapSettingsPage? _roadmapPage;
    private ReviewSettingsPage? _reviewPage;
    private AiSentencePhraser? _phraser;
    private AiVocabularyExplainer? _explainer;
    private VocabularyWorkflow? _vocabularyWorkflow;
    private SentenceWindow? _sentenceWindow;
    private FlashcardWindow? _flashcardWindow;
    private PracticeWindow? _practiceWindow;
    private bool _practiceActive;
    private LauncherWindow? _launcher;
    private SettingsWindow? _settingsWindow;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var initial = _store.Load();
            _saveQueue = new SettingsPersistenceQueue(_store.SaveAsync);
            var controller = new MacAppController(initial, settings => _saveQueue.Queue(settings));
            var clients = new Dictionary<AiProvider, IJsonLlmClient>
            {
                [AiProvider.Gemini] = new GeminiJsonClient(_keyStore.Load),
                [AiProvider.Groq] = OpenAiCompatibleJsonClient.ForGroq(_groqKeyStore.Load),
                [AiProvider.Claude] = new AnthropicJsonClient(_claudeKeyStore.Load)
            };
            _clientList = clients.Values.OfType<IDisposable>().ToArray();
            _llm = new SwitchingJsonClient(() => controller.Settings.AiProvider, clients);
            var audioCache = new AudioCacheManager();
            _audio = new SentenceAudioPlayback(new MacAudioPlayer(), new EdgeNeuralTtsService(), audioCache);
            _pteLibrary = new PteWritingLibrary(new JsonPteWritingStore());
            _writingHistory = new WritingHistoryBook(new JsonWritingHistoryStore());
            _pteCoach = new AiPteWritingCoach(_llm);
            _pteWritingPage = new PteWritingSettingsPage(controller, _pteCoach, _pteLibrary, _writingHistory);
            _grammarTutor = new AiGrammarTutor(_llm);
            _grammarLibrary = new GrammarLessonLibrary(_grammarTutor, new JsonGrammarLessonStore());
            _grammarPage = new GrammarSettingsPage(controller, _grammarLibrary);
            _roadmapPage = new RoadmapSettingsPage(controller, id => _settingsWindow?.SelectPage(id));
            _reviewPage = new ReviewSettingsPage(_writingHistory);
            _phraser = new AiSentencePhraser(_llm);
            _explainer = new AiVocabularyExplainer(_llm);
            _vocabularyWorkflow = new VocabularyWorkflow(_explainer, () => controller.Settings, controller.Update);
            _practiceWindow = new PracticeWindow(controller, OpenSettings, active =>
            {
                _practiceActive = active;
                ApplyDisplay(controller);
            }, _audio);
            _settingsWindow = new SettingsWindow(controller, _phraser, _keyStore, _loginItems,
                list => _practiceWindow.Start(list),
                () => { _settingsWindow?.AllowClose(); desktop.Shutdown(); }, _explainer,
                _groqKeyStore, _claudeKeyStore, _pteWritingPage, _roadmapPage, _grammarPage, _reviewPage, audioCache,
                new AiSentenceSplitter(_llm));
            _sentenceWindow = new SentenceWindow(controller, _vocabularyWorkflow, OpenSettings, _audio,
                () => { var list = controller.ActiveList; if (list.Sentences.Count > 0) _practiceWindow.Start(list); },
                () => { _settingsWindow?.AllowClose(); desktop.Shutdown(); });
            _flashcardWindow = new FlashcardWindow(controller, OpenSettings);
            _launcher = new LauncherWindow(OpenSettings);
            desktop.MainWindow = _settingsWindow;
            if (TryGetFeature(typeof(IActivatableLifetime)) is IActivatableLifetime activatable)
            {
                // Clicking the Dock icon while Settings is hidden reopens it.
                activatable.Activated += (_, e) =>
                {
                    if (e.Kind == ActivationKind.Reopen) OpenSettings();
                };
            }
            controller.Changed += (_, _) => ApplyDisplay(controller);
            var savedPosition = new PixelPoint((int)initial.Left, (int)initial.Top);
            var primaryScreen = _sentenceWindow.Screens.Primary;
            _sentenceWindow.Position = primaryScreen is null
                ? savedPosition
                : MacWindowPosition.Clamp(savedPosition, primaryScreen.WorkingArea,
                    (int)Math.Ceiling(760 * primaryScreen.Scaling), (int)Math.Ceiling(120 * primaryScreen.Scaling));
            ApplyDisplay(controller);
            desktop.Exit += (_, _) =>
            {
                foreach (var client in _clientList) client.Dispose();
                _audio?.Dispose();
                _pteWritingPage?.Dispose();
                _grammarPage?.Dispose();
                _vocabularyWorkflow?.Dispose();
                if (_saveQueue is not null)
                    Task.Run(_saveQueue.FlushAsync).GetAwaiter().GetResult();
            };
        }
        base.OnFrameworkInitializationCompleted();
    }

    private void OpenSettings()
    {
        _settingsWindow?.Show();
        _settingsWindow?.Activate();
    }

    private void ApplyDisplay(MacAppController controller)
    {
        if (_sentenceWindow is not null)
        {
            if (controller.Settings.ShowSentenceOverlay && !_practiceActive) _sentenceWindow.Show();
            else _sentenceWindow.Hide();
        }
        if (_launcher is not null)
        {
            if (controller.ShowLauncher) _launcher.Show();
            else _launcher.Hide();
        }
        if (_flashcardWindow is not null)
        {
            if (controller.Settings.ShowFloatingFlashcard) _flashcardWindow.Show();
            else _flashcardWindow.Hide();
        }
    }
}
