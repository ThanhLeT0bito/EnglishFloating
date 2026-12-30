using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using PteFloatingSentence.Mac.Infrastructure;
using PteFloatingSentence.Windows.Infrastructure;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows;
using PteFloatingSentence.Windows.LiveTranscript;

namespace PteFloatingSentence.Mac;

public partial class App : Application
{
    private static readonly TimeSpan LessonTimeout = TimeSpan.FromSeconds(90);
    private static readonly TimeSpan LessonAttemptTimeout = TimeSpan.FromSeconds(45);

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
    private PteSkillsPage? _pteSkillsPage;
    private LiveTranscriptPage? _transcriptPage;
    private ConversationPage? _conversationPage;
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
    private bool _writingActive;
    private FloatingWritingWindow? _floatingWriting;
    private WritingPracticeView? _writingPage;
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
            var claudeCli = new CliJsonClient(AiProvider.ClaudeCli, () => controller.Settings.ClaudeCliModel);
            var kiroCli = new CliJsonClient(AiProvider.KiroCli);
            var clients = new Dictionary<AiProvider, IJsonLlmClient>
            {
                [AiProvider.Gemini] = new GeminiJsonClient(_keyStore.Load),
                [AiProvider.Groq] = OpenAiCompatibleJsonClient.ForGroq(_groqKeyStore.Load),
                [AiProvider.Claude] = new AnthropicJsonClient(_claudeKeyStore.Load),
                [AiProvider.ClaudeCli] = claudeCli,
                [AiProvider.KiroCli] = kiroCli
            };
            var lessonClients = new Dictionary<AiProvider, IJsonLlmClient>
            {
                [AiProvider.Gemini] = new GeminiJsonClient(_keyStore.Load, timeout: LessonTimeout, attemptTimeout: LessonAttemptTimeout),
                [AiProvider.Groq] = OpenAiCompatibleJsonClient.ForGroq(_groqKeyStore.Load, timeout: LessonTimeout, attemptTimeout: LessonAttemptTimeout),
                [AiProvider.Claude] = new AnthropicJsonClient(_claudeKeyStore.Load, timeout: LessonTimeout, attemptTimeout: LessonAttemptTimeout),
                [AiProvider.ClaudeCli] = claudeCli,
                [AiProvider.KiroCli] = kiroCli
            };
            _clientList = clients.Values.Concat(lessonClients.Values).OfType<IDisposable>().Distinct().ToArray();
            _llm = new SwitchingJsonClient(() => controller.Settings.AiProvider, clients, () => controller.Settings);
            var lessonLlm = new SwitchingJsonClient(() => controller.Settings.AiProvider, lessonClients, () => controller.Settings);
            var appDataDir = Path.GetDirectoryName(_store.FilePath)!;
            var audioCache = new AudioCacheManager(Path.Combine(appDataDir, "audio-cache"));
            var tts = new EdgeNeuralTtsService();
            _audio = new SentenceAudioPlayback(new MacAudioPlayer(), tts, audioCache);
            var pteStore = new PteStore(Path.Combine(appDataDir, "Pte", "v1"));
            try { pteStore.RecoverExpired(TimeProvider.System); }
            catch (Exception ex) when (PteSkillsPage.IsStorageError(ex)) { /* retried when PTE Skills opens */ }
            var lecture = new LectureReader(tts, audioCache, () => new MacAudioPlayer(), () => controller.Settings);
            var meeting = new MeetingServices
            {
                Recordings = new TranscriptRecordingStore(Path.Combine(appDataDir, "transcripts")),
                Conversations = new ConversationStore(Path.Combine(appDataDir, "conversations")),
                DeepgramKey = new MacKeychainApiKeyStore(account: MacKeychainApiKeyStore.DeepgramAccount),
                Assistant = new AiTranscriptAssistant(_llm),
                NewPlayback = () => new SentenceAudioPlayback(new MacAudioPlayer(), tts, audioCache),
                Voice = () => (controller.Settings.TtsVoice, controller.Settings.TtsSpeed)
            };
            _transcriptPage = new LiveTranscriptPage(controller, meeting);
            _conversationPage = new ConversationPage(meeting);
            _pteSkillsPage = new PteSkillsPage(pteStore, new AiPteAuthor(_llm), new AiSwtReviewer(_llm),
                new RetellView
                {
                    Speak = lecture.ReadAsync, Recognize = RetellTranscriber.TranscribeAsync,
                    NewRecorder = () => new MacRetellRecorder(meeting.Recordings.LoadOptions().MicrophoneDeviceId),
                    MicBusy = () => _transcriptPage.IsRecording || _conversationPage.IsActive
                });
            _pteLibrary = new PteWritingLibrary(new JsonPteWritingStore(Path.Combine(appDataDir, "writing-essays.json")));
            _writingHistory = new WritingHistoryBook(new JsonWritingHistoryStore(Path.Combine(appDataDir, "writing-history.json")));
            _pteCoach = new AiPteWritingCoach(_llm);
            _pteWritingPage = new PteWritingSettingsPage(controller, _pteCoach, _pteLibrary, _writingHistory);
            _grammarTutor = new AiGrammarTutor(lessonLlm);
            _grammarLibrary = new GrammarLessonLibrary(_grammarTutor, new JsonGrammarLessonStore(Path.Combine(appDataDir, "grammar-lessons.json")));
            _grammarPage = new GrammarSettingsPage(controller, _grammarLibrary, _writingHistory);
            var writingCoach = new AiWritingCoach(_llm);
            void Learn(GrammarTopic topic)
            {
                _settingsWindow?.SelectPage(SettingsPageId.Grammar);
                OpenSettings();
                _ = _grammarPage.OpenTopicAsync(topic);
            }
            _writingPage = new WritingPracticeView(controller, writingCoach, _writingHistory, _audio);
            _writingPage.OpenLesson += Learn;
            void Quit() { _settingsWindow?.AllowClose(); desktop.Shutdown(); }
            void StartPractice()
            {
                var list = controller.ActiveList;
                if (list.Sentences.Count > 0) _practiceWindow?.Start(list);
                else
                {
                    _settingsWindow?.SelectPage(SettingsPageId.Sentences);
                    OpenSettings();
                }
            }
            _floatingWriting = new FloatingWritingWindow(controller, writingCoach, _writingHistory, _audio, active =>
            {
                _writingActive = active;
                ApplyDisplay(controller);
            }, Learn, StartPractice, OpenSettings, Quit);
            void StartWriting()
            {
                if (_practiceActive) _practiceWindow?.Stop();
                _ = _floatingWriting.StartAsync(_sentenceWindow?.Position ?? new PixelPoint(120, 120));
            }
            _writingPage.OpenFloating += () => { _settingsWindow?.Hide(); StartWriting(); };
            _roadmapPage = new RoadmapSettingsPage(controller, id => _settingsWindow?.SelectPage(id),
                _writingHistory, _grammarPage, _pteWritingPage, _writingPage);
            _roadmapPage.SwtRequested += () =>
            {
                _settingsWindow?.SelectPage(SettingsPageId.PteSkills);
                _pteSkillsPage.OpenSwtLibrary();
            };
            _reviewPage = new ReviewSettingsPage(_writingHistory);
            _phraser = new AiSentencePhraser(_llm);
            _explainer = new AiVocabularyExplainer(_llm);
            _vocabularyWorkflow = new VocabularyWorkflow(_explainer, () => controller.Settings, controller.Update);
            _practiceWindow = new PracticeWindow(controller, OpenSettings, active =>
            {
                if (active) _floatingWriting.Stop();
                _practiceActive = active;
                ApplyDisplay(controller);
            }, _audio, StartWriting, Quit);
            _settingsWindow = new SettingsWindow(controller, _phraser, _keyStore, _loginItems,
                list => _practiceWindow.Start(list),
                Quit, _explainer,
                _groqKeyStore, _claudeKeyStore, _pteWritingPage, _roadmapPage, _grammarPage, _reviewPage, audioCache,
                new AiSentenceSplitter(_llm), _audio, new AiVocabularyChecker(_llm), _writingPage, _pteSkillsPage,
                _transcriptPage, _conversationPage);
            _sentenceWindow = new SentenceWindow(controller, _vocabularyWorkflow, OpenSettings, _audio,
                StartPractice, Quit, StartWriting);
            _flashcardWindow = new FlashcardWindow(controller, () =>
            {
                _settingsWindow.SelectPage(SettingsPageId.Flashcards);
                OpenSettings();
            }, _audio);
            _launcher = new LauncherWindow(OpenSettings,
                () => controller.Update(controller.Settings with { ShowSentenceOverlay = true }));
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
            var targetScreen = _sentenceWindow.Screens.All.FirstOrDefault(s => s.WorkingArea.Contains(savedPosition))
                ?? _sentenceWindow.Screens.Primary;
            _sentenceWindow.Position = targetScreen is null
                ? savedPosition
                : MacWindowPosition.Clamp(savedPosition, targetScreen.WorkingArea,
                    (int)Math.Ceiling(760 * targetScreen.Scaling), (int)Math.Ceiling(120 * targetScreen.Scaling));
            ApplyDisplay(controller);
            desktop.Exit += (_, _) =>
            {
                _pteSkillsPage?.Suspend();
                _transcriptPage?.StopForExit();
                _conversationPage?.StopForExit();
                _floatingWriting?.DisposeContent();
                _writingPage?.Dispose();
                _pteWritingPage?.Dispose();
                _roadmapPage?.Dispose();
                _grammarPage?.Dispose();
                _vocabularyWorkflow?.Dispose();
                _audio?.Dispose();
                foreach (var client in _clientList) client.Dispose();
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
            if (controller.Settings.ShowSentenceOverlay && !_practiceActive && !_writingActive) _sentenceWindow.Show();
            else _sentenceWindow.Hide();
        }
        if (_launcher is not null)
        {
            if (controller.ShowLauncher && !_practiceActive && !_writingActive) _launcher.Show();
            else _launcher.Hide();
        }
        if (_flashcardWindow is not null)
        {
            if (controller.Settings.ShowFloatingFlashcard) _flashcardWindow.Show();
            else _flashcardWindow.Hide();
        }
    }
}
