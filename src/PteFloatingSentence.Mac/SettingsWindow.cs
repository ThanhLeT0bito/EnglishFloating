using Avalonia;
using static PteFloatingSentence.Mac.SettingsUi;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows;
using PteFloatingSentence.Windows.Infrastructure;
using PteFloatingSentence.Mac.Infrastructure;

namespace PteFloatingSentence.Mac;

public sealed partial class SettingsWindow : Window
{
    private static readonly IBrush PanelBg = Brush.Parse("#FF111827");
    private static readonly IBrush PanelBorder = Brush.Parse("#FF334155");
    private static readonly IBrush TextPrimary = Brush.Parse("#FFF8FAFC");
    private static readonly IBrush TextMuted = Brush.Parse("#FF94A3B8");
    private static readonly IBrush AccentText = Brush.Parse("#FF38BDF8");

    private readonly MacAppController _controller;
    private readonly ISentencePhraser _phraser;
    private readonly Action<StudyList> _startPractice;
    private readonly Action _quit;
    private readonly MacKeychainApiKeyStore _keyStore;
    private readonly MacKeychainApiKeyStore _groqKeyStore;
    private readonly MacKeychainApiKeyStore _claudeKeyStore;
    private readonly MacLoginItemRegistration _loginItems;
    private readonly IAudioCacheManager _audioCache;
    private readonly ISentenceSplitter? _splitter;
    private Button? _addBtn;
    private Button? _addWithAiBtn;
    private Button? _aiSplitBtn;
    private bool _aiBusy;

    private readonly ListBox _lists = new() { Name = "StudyListList" };
    private readonly ListBox _sentences = new() { Name = "SentenceList" };
    private readonly TextBox _listName = new() { PlaceholderText = "List name" };
    private readonly TextBox _sentenceInput = new()
    {
        PlaceholderText = "Type a sentence — or paste many: one per line, a numbered list, or a paragraph (split at . ? !).",
        AcceptsReturn = true,
        TextWrapping = TextWrapping.Wrap,
        MinHeight = 44, MaxHeight = 100,
        VerticalContentAlignment = VerticalAlignment.Top
    };
    private readonly TextBlock _message = new() { TextWrapping = TextWrapping.Wrap, Foreground = TextMuted };
    private readonly TextBlock _loginStatus = new() { TextWrapping = TextWrapping.Wrap, Foreground = TextMuted };
    private readonly CheckBox _launchAtLogin = new() { Content = "Launch EnglishFloating when I sign in" };
    private readonly CheckBox _showSentence = new() { Content = "Show sentence overlay" };
    private readonly CheckBox _showVocabulary = new() { Content = "Enable vocabulary highlight & cards" };
    private readonly CheckBox _showFlashcard = new() { Content = "Show floating flashcard" };
    private readonly TextBox _fontSize = new() { PlaceholderText = "Font size (12–96)" };
    private readonly TextBox _textColor = new() { PlaceholderText = "#FFFFFF", Width = 140 };
    private readonly TextBox _opacity = new() { PlaceholderText = "Background opacity (0–1)" };
    private readonly ComboBox _voice = new() { MinWidth = 260 };
    private readonly Slider _speed = new() { Minimum = 0.8, Maximum = 1.2, TickFrequency = 0.05, IsSnapToTickEnabled = true, Width = 260 };
    private readonly TextBlock _speedLabel = new() { Foreground = TextMuted, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _cacheLabel = new() { Foreground = TextMuted, VerticalAlignment = VerticalAlignment.Center };

    private readonly TextBlock _pageTitle = new() { FontSize = 20, FontWeight = FontWeight.SemiBold, Foreground = TextPrimary };
    private readonly TextBlock _pageSubtitle = new() { FontSize = 12, Foreground = TextMuted, Margin = new Thickness(0, 4, 0, 0) };
    private readonly ContentControl _pageHost = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
    private readonly Dictionary<SettingsPageId, (string Title, string Subtitle, Control Page, Button NavButton)> _pages = [];

    private static readonly (string Id, string Name)[] Voices =
    [
        ("random", "🎲 Random (shuffle voices & accents)"),
        ("en-US-JennyNeural", "US - Jenny - Female"),
        ("en-US-GuyNeural", "US - Guy - Male"),
        ("en-AU-NatashaNeural", "AU - Natasha - Female - PTE"),
        ("en-AU-WilliamNeural", "AU - William - Male - PTE"),
        ("en-GB-SoniaNeural", "UK - Sonia - Female")
    ];

    private StudyListDraft _draft;
    private bool _refreshing;
    private bool _listEditsDirty;
    private bool _displayEditsDirty;
    private bool _allowClose;

    public int PageCount => _pages.Count;
    private const double CompactWidth = 860;
    private Action _closeMenu = () => { };

    public SettingsPageId CurrentPageId { get; private set; } = SettingsPageId.Sentences;

    public SettingsWindow(
        MacAppController controller,
        ISentencePhraser phraser,
        MacKeychainApiKeyStore keyStore,
        MacLoginItemRegistration loginItems,
        Action<StudyList> startPractice,
        Action quit,
        IVocabularyExplainer? explainer = null,
        MacKeychainApiKeyStore? groqKeyStore = null,
        MacKeychainApiKeyStore? claudeKeyStore = null,
        Control? pteWritingPage = null,
        Control? roadmapPage = null,
        Control? grammarPage = null,
        Control? reviewPage = null,
        IAudioCacheManager? audioCache = null,
        ISentenceSplitter? splitter = null,
        ISentenceAudioPlayback? practiceAudio = null, IVocabularyChecker? checker = null, WritingPracticeView? writingPage = null, PteSkillsPage? pteSkillsPage = null,
        LiveTranscriptPage? transcriptPage = null, ConversationPage? conversationPage = null)
    {
        _controller = controller;
        _phraser = phraser;
        _keyStore = keyStore;
        _groqKeyStore = groqKeyStore ?? new MacKeychainApiKeyStore(account: MacKeychainApiKeyStore.GroqAccount);
        _claudeKeyStore = claudeKeyStore ?? new MacKeychainApiKeyStore(account: MacKeychainApiKeyStore.ClaudeAccount);
        _loginItems = loginItems;
        _startPractice = startPractice;
        _quit = quit;
        _audioCache = audioCache ?? new AudioCacheManager();
        _splitter = splitter;
        _draft = NewDraft();

        _voice.ItemsSource = Voices.Select(v => new ComboBoxItem { Content = v.Name, Tag = v.Id }).ToArray();
        _voice.SelectionChanged += (_, _) => { if (!_refreshing) _displayEditsDirty = true; };
        _speed.ValueChanged += (_, _) =>
        {
            _speedLabel.Text = $"{_speed.Value:0.00}×";
            if (!_refreshing) _displayEditsDirty = true;
        };
        _listName.TextChanging += (_, _) => { if (!_refreshing) _listEditsDirty = true; };
        _fontSize.TextChanging += (_, _) => { if (!_refreshing) _displayEditsDirty = true; };
        _textColor.TextChanging += (_, _) => { if (!_refreshing) _displayEditsDirty = true; };
        _opacity.TextChanging += (_, _) => { if (!_refreshing) _displayEditsDirty = true; };
        foreach (var check in new[] { _showSentence, _showVocabulary, _showFlashcard })
            check.IsCheckedChanged += (_, _) => { if (!_refreshing) _displayEditsDirty = true; };

        Classes.Add("settings");
        Title = "Settings · PTE Floating Sentence";
        Width = 1020;
        Height = 720;
        MinWidth = 640;
        MinHeight = 560;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var navList = new StackPanel { Spacing = 4 };
        void AddGroup(string title) => navList.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 10,
            FontWeight = FontWeight.SemiBold,
            Foreground = Brush.Parse("#FF64748B"),
            Margin = new Thickness(12, navList.Children.Count == 0 ? 0 : 14, 0, 4)
        });
        void AddPage(SettingsPageId id, string navLabel, string title, string subtitle, Control page)
        {
            var btn = new Button { Content = navLabel, Classes = { "nav" } };
            btn.Click += (_, _) => SelectPage(id);
            navList.Children.Add(btn);
            _pages[id] = (title, subtitle, page, btn);
        }

        AddGroup("SENTENCES & VOCABULARY");
        AddPage(SettingsPageId.Sentences, "Sentences", "Sentences", "Manage study lists and sentence practice order", BuildStudyListsPage());
        var practicePage = new PracticeSettingsPage(controller, practiceAudio);
        AddPage(SettingsPageId.Practice, "Practice", "Practice", "Practice sentences with masked hidden words", practicePage);
        PropertyChanged += (_, e) => { if (e.Property == IsVisibleProperty && !IsVisible) practicePage.StopAudio(); };
        AddPage(SettingsPageId.Flashcards, "Flashcards", "Flashcards", "Study sentence vocabulary and custom decks", new FlashcardSettingsPage(controller, explainer, practiceAudio, checker));
        AddPage(SettingsPageId.Review, "Review", "Writing Mistakes", "Look back at your recent writing mistakes", reviewPage ?? new TextBlock { Text = "Review unavailable.", Margin = new Thickness(20) });

        AddGroup("WRITING & GRAMMAR");
        AddPage(SettingsPageId.Roadmap, "Roadmap", "Roadmap", "Your writing and grammar path, one stage at a time, with a short session each day", roadmapPage ?? new RoadmapSettingsPage(controller, SelectPage));
        AddPage(SettingsPageId.PteSkills, "PTE Skills", "PTE Skills", "Read by topic and build the skills used across PTE tasks", (Control?)pteSkillsPage ?? Hint("PTE Skills unavailable."));
        PropertyChanged += (_, e) =>
        {
            if (e.Property != IsVisibleProperty || pteSkillsPage == null) return;
            if (!IsVisible) pteSkillsPage.Suspend();
            else if (CurrentPageId == SettingsPageId.PteSkills) pteSkillsPage.Resume();
        };
        AddPage(SettingsPageId.Writing, "Writing", "Writing", "Translate Vietnamese sentences into English and get AI feedback",
            (Control?)writingPage ?? Hint("Writing unavailable."));
        AddPage(SettingsPageId.PteWriting, "PTE Writing", "PTE Writing", "Write about a situation, get a grammar and tense review, and write it again", pteWritingPage ?? new TextBlock { Text = "PTE Writing unavailable.", Margin = new Thickness(20) });
        AddPage(SettingsPageId.Grammar, "Grammar", "Grammar", "Understand the grammar you get wrong, then practice it", grammarPage ?? new TextBlock { Text = "Grammar unavailable.", Margin = new Thickness(20) });

        AddGroup("MEETING");
        AddPage(SettingsPageId.LiveTranscript, "Live Transcript", "Live Transcript", "Live English captions for meetings — record, then rename or export",
            (Control?)transcriptPage ?? Hint("Live Transcript unavailable."));
        AddPage(SettingsPageId.Conversation, "Conversation", "Conversation", "Speak English with an AI partner that answers aloud and corrects you",
            (Control?)conversationPage ?? Hint("Conversation unavailable."));
        PropertyChanged += (_, e) =>
        {
            // Never keep listening without a visible window.
            if (e.Property != IsVisibleProperty || IsVisible) return;
            _ = transcriptPage?.StopAsync();
            _ = conversationPage?.StopAsync();
        };

        AddGroup("APP");
        AddPage(SettingsPageId.Display, "Display", "Display", "Configure floating sentence and flashcard overlay preferences", BuildDisplayPage());
        AddPage(SettingsPageId.Ai, "AI", "AI", "Choose the AI provider and manage API keys", BuildAiPage());

        // Left navigation rail card
        var railHeader = new StackPanel { Margin = new Thickness(6, 4, 6, 18) };
        railHeader.Children.Add(new TextBlock { Text = "Settings", FontSize = 18, FontWeight = FontWeight.Bold, Foreground = TextPrimary });
        railHeader.Children.Add(new TextBlock { Text = "PTE Floating Sentence", FontSize = 11, Foreground = TextMuted, Margin = new Thickness(0, 3, 0, 0) });

        var railDock = new DockPanel();
        DockPanel.SetDock(railHeader, Dock.Top);
        railDock.Children.Add(railHeader);
        railDock.Children.Add(new ScrollViewer { Content = navList, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto });

        var railCard = new Border
        {
            Background = PanelBg,
            BorderBrush = PanelBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(14),
            Child = railDock
        };

        // Right main content card
        var pageHeader = new StackPanel { Margin = new Thickness(0, 0, 0, 16), Spacing = 6 };
        var menu = new Button { Content = "☰ Menu", Classes = { "secondary" }, IsVisible = false };
        pageHeader.Children.Add(SettingsUi.Pair(_pageTitle, menu));
        pageHeader.Children.Add(_pageSubtitle);
        if (roadmapPage is RoadmapSettingsPage roadmap) pageHeader.Children.Add(roadmap.SessionBanner);

        var contentGrid = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
        contentGrid.Children.Add(pageHeader);
        Grid.SetRow(_pageHost, 1);
        contentGrid.Children.Add(_pageHost);

        var mainCard = new Border
        {
            Background = PanelBg,
            BorderBrush = PanelBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(20),
            Child = contentGrid
        };

        var root = new Grid
        {
            Margin = new Thickness(18),
            ColumnDefinitions = new ColumnDefinitions("200,16,*")
        };
        root.Children.Add(railCard);
        Grid.SetColumn(mainCard, 2);
        root.Children.Add(mainCard);
        Content = root;

        // A narrow window hides the navigation behind the Menu button, so every page keeps its space.
        void ShowRail(bool open) => railCard.IsVisible = open || !menu.IsVisible;
        void ArrangeRail()
        {
            var compact = ClientSize.Width < CompactWidth;
            if (compact == menu.IsVisible) return;
            menu.IsVisible = compact;
            root.ColumnDefinitions = new ColumnDefinitions(compact ? "0,0,*" : "200,16,*");
            Grid.SetColumn(railCard, compact ? 2 : 0);
            railCard.Width = compact ? 200 : double.NaN;
            railCard.HorizontalAlignment = compact ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;
            railCard.ZIndex = compact ? 1 : 0;
            ShowRail(false);
        }
        menu.Click += (_, _) => { ShowRail(!railCard.IsVisible); _pages[CurrentPageId].NavButton.BringIntoView(); };
        _pageHost.AddHandler(PointerPressedEvent, (_, _) => ShowRail(false), Avalonia.Interactivity.RoutingStrategies.Tunnel);
        _closeMenu = () => ShowRail(false);
        SizeChanged += (_, _) => ArrangeRail();
        ArrangeRail();

        Closing += (_, e) =>
        {
            if (!ShouldHideInsteadOfClose(_allowClose, e.CloseReason)) return;
            e.Cancel = true;
            Hide();
        };
        void OnControllerChanged(object? _, EventArgs __)
        {
            _draft.UpdateSettingsFromApp(_controller.Settings);
            Refresh();
        }
        _controller.Changed += OnControllerChanged;
        Closed += (_, _) => _controller.Changed -= OnControllerChanged;
        SelectPage(SettingsPageId.Sentences);
        Refresh();
    }

    public void SelectPage(SettingsPageId id)
    {
        if (!_pages.TryGetValue(id, out var entry)) return;
        CurrentPageId = id;
        _pageTitle.Text = entry.Title;
        _pageSubtitle.Text = entry.Subtitle;
        _pageHost.Content = entry.Page;
        foreach (var (pageId, item) in _pages)
            item.NavButton.Classes.Set("active", pageId == id);
        entry.NavButton.BringIntoView();
        _closeMenu();
        if (id == SettingsPageId.Display) { _displayStatus.Text = ""; UpdateCacheLabel(); }
    }

    private readonly ComboBox _floatingDeck = new() { Width = 285 };
    private readonly Slider _delay = new() { Minimum = 1, Maximum = 5, TickFrequency = 1, IsSnapToTickEnabled = true, Width = 220 };
    private readonly RadioButton _writePen = new() { Content = "Writing practice", GroupName = "pen" };
    private readonly RadioButton _listPen = new() { Content = "Practice my list", GroupName = "pen" };
    private readonly TextBlock _displayStatus = Hint("");

    private Control BuildDisplayPage()
    {
        var deckRow = Flow(Hint("Deck to display"), _floatingDeck);
        _showFlashcard.IsCheckedChanged += (_, _) => deckRow.IsVisible = _showFlashcard.IsChecked == true;
        deckRow.IsVisible = false;
        _floatingDeck.SelectionChanged += (_, _) => { if (!_refreshing) _displayEditsDirty = true; };
        _writePen.IsCheckedChanged += (_, _) => { if (!_refreshing) _displayEditsDirty = true; };
        var signIn = Command("Apply launch at login", () =>
        {
            try
            {
                _loginItems.SetEnabled(_launchAtLogin.IsChecked == true);
                _loginStatus.Text = _loginItems.IsEnabled() ? "Enabled." : "Disabled.";
                _loginStatus.IsVisible = true;
            }
            catch (Exception error) { _loginStatus.Text = error.Message; }
            _loginStatus.IsVisible = !string.IsNullOrWhiteSpace(_loginStatus.Text);
        });
        var overlays = PanelCard(Column(Heading("Overlay visibility"),
            Hint("Control which study layers float over your desktop during practice."),
            Copy("Sentence Overlay", 13, Sky, true), Flow(_showSentence, _showVocabulary),
            Copy("Flashcard Overlay", 13, Sky, true), _showFlashcard, deckRow,
            Flow(_launchAtLogin, signIn), _loginStatus,
            Hint("When both overlays are hidden, use the launcher to restore them or open Settings.")));
        var delayLabel = Copy($"{(int)_delay.Value}s", 13, Sky);
        _delay.ValueChanged += (_, _) =>
        {
            delayLabel.Text = $"{(int)_delay.Value}s";
            if (!_refreshing) _displayEditsDirty = true;
        };
        _voice.Width = 310;
        _voice.HorizontalAlignment = HorizontalAlignment.Left;
        _speed.Width = 220;
        var audio = PanelCard(Column(Heading("Speech Audio (TTS)"),
            Hint("Configure speech voice, playback speed, and offline audio cache."),
            Copy("Voice & Accent", bold: true), _voice,
            Copy("Playback Speed", bold: true), Flow(_speed, _speedLabel),
            Copy("Practice Audio Countdown", bold: true),
            Hint("Delay playback after moving to a new sentence in floating practice."), Flow(_delay, delayLabel),
            Copy("Pen button on the floating sentence", bold: true),
            Flow(_writePen, _listPen), Hint("Choose AI writing practice or listen and type sentences from your active list."),
            Copy("Audio Cache", bold: true),
            Flow(_cacheLabel, Command("Clear Cache", () =>
            {
                try { _audioCache.ClearCache(); UpdateCacheLabel(); }
                catch (Exception ex) { _displayStatus.Text = ex.Message; }
            })), Hint("Generated speech is cached locally for offline replay.")));
        _fontSize.Width = _opacity.Width = 100;
        var palette = Flow(_textColor);
        foreach (var (name, hex) in new[] { ("White", "#FFFFFF"), ("Sky", "#38BDF8"), ("Mint", "#34D399"), ("Amber", "#FBBF24") })
        {
            var swatch = Command(name, () => _textColor.Text = hex);
            swatch.Foreground = Brush.Parse(hex);
            palette.Children.Add(swatch);
        }
        var typography = PanelCard(Column(Heading("Typography & background"),
            Flow(Copy("Font size (12–96)"), _fontSize, Copy("Opacity (0–1)"), _opacity),
            Copy("Text color (hex)"), palette));
        var body = Column(overlays, audio, typography, Command("Quit EnglishFloating", _quit, "danger"));
        body.Spacing = 14;
        var footer = Pair(_displayStatus, Flow(Command("Save changes", SaveDisplay, ""), Command("Cancel", () =>
        {
            _displayEditsDirty = false;
            _displayStatus.Text = "";
            Refresh();
        })));
        Grid.SetRow(footer, 1);
        UpdateCacheLabel();
        return new Grid { RowDefinitions = new RowDefinitions("*,Auto"), RowSpacing = 14,
            Children = { new ScrollViewer { Content = body }, footer } };
    }

    private void SaveDisplay()
    {
        _displayStatus.Foreground = Error;
        if (!double.TryParse(_fontSize.Text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var size) || !double.IsFinite(size) || size is < 12 or > 96 ||
            !double.TryParse(_opacity.Text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var opacity) || !double.IsFinite(opacity) || opacity is < 0 or > 1)
        {
            _displayStatus.Text = "Font size must be 12–96 and opacity 0–1.";
            return;
        }
        var rawColor = string.IsNullOrWhiteSpace(_textColor.Text) ? AppSettings.Default.TextColor : _textColor.Text.Trim();
        if (!Color.TryParse(rawColor, out var parsedColor)) { _displayStatus.Text = "Enter a valid text color."; return; }
        var color = $"#{parsedColor.A:X2}{parsedColor.R:X2}{parsedColor.G:X2}{parsedColor.B:X2}";
        var deck = (_floatingDeck.SelectedItem as ComboBoxItem)?.Tag as string;
        var settings = _controller.Settings;
        _controller.Update(settings with
        {
            ShowSentenceOverlay = _showSentence.IsChecked == true, ShowVocabularyCards = _showVocabulary.IsChecked == true,
            ShowFloatingFlashcard = _showFlashcard.IsChecked == true,
            ActiveFlashcardDeckKey = FlashcardDeckProjection.GetDeckSummaries(settings).Any(d => d.DeckKey == deck) ? deck : settings.ActiveFlashcardDeckKey,
            FontSize = size, TextColor = color, BackgroundOpacity = opacity,
            TtsVoice = (_voice.SelectedItem as ComboBoxItem)?.Tag as string ?? settings.TtsVoice,
            TtsSpeed = Math.Round(_speed.Value, 2), PracticeAudioDelaySeconds = (int)_delay.Value,
            PenAction = _listPen.IsChecked == true ? FloatingPenAction.ListPractice : FloatingPenAction.Writing
        });
        _displayEditsDirty = false;
        Refresh();
        _displayStatus.Foreground = Success;
        _displayStatus.Text = "Display settings saved.";
    }

    private void UpdateCacheLabel()
    {
        try
        {
            var mb = _audioCache.GetTotalCacheSizeBytes() / (1024.0 * 1024.0);
            var limit = (_audioCache as AudioCacheManager)?.MaxSizeBytes ?? AudioCacheManager.DefaultMaxCacheSizeBytes;
            _cacheLabel.Text = $"Cache size: {mb:0.0} MB / {limit / (1024 * 1024)} MB";
        }
        catch { _cacheLabel.Text = "Offline audio cache unavailable"; }
    }

    public void AllowClose() => _allowClose = true;

    // Cmd+Q, Dock → Quit, logout and restart must never be blocked by the hide-on-close behavior.
    public static bool ShouldHideInsteadOfClose(bool allowClose, WindowCloseReason reason) =>
        !allowClose && reason is not (WindowCloseReason.ApplicationShutdown or WindowCloseReason.OSShutdown);

    private Control BuildAiPage() => new ScrollViewer
    {
        Content = new AiSettingsPage(_controller, new Dictionary<AiProvider, MacKeychainApiKeyStore>
        {
            [AiProvider.Gemini] = _keyStore,
            [AiProvider.Groq] = _groqKeyStore,
            [AiProvider.Claude] = _claudeKeyStore
        }),
        VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto
    };

    private void UpdateAddButtons()
    {
        _workspace.IsEnabled = !_aiBusy;
        var count = SentenceSplitter.Split(_sentenceInput.Text).Count;
        if (_addBtn is not null)
        {
            _addBtn.Content = count > 1 ? $"＋ Add {count} sentences" : "＋ Add sentence";
            _addBtn.IsEnabled = !_aiBusy;
        }
        if (_addWithAiBtn is not null)
        {
            _addWithAiBtn.Content = count > 1 ? $"✨ AI phrased ({count})" : "✨ AI phrased";
            _addWithAiBtn.IsEnabled = !_aiBusy;
        }
        if (_aiSplitBtn is not null)
        {
            _aiSplitBtn.IsEnabled = !_aiBusy && _splitter is not null;
        }
    }

    private async Task SplitWithAiAsync()
    {
        if (_splitter is null || _aiBusy) return;
        var raw = _sentenceInput.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(raw)) { _message.Text = AiSentenceSplitter.EmptyMessage; return; }
        _aiBusy = true;
        if (_aiSplitBtn is not null) _aiSplitBtn.Content = "✨ Splitting…";
        UpdateAddButtons();
        try
        {
            var sentences = await _splitter.SplitAsync(raw);
            if (sentences.Count == 0) { _message.Text = AiSentenceSplitter.InvalidMessage; return; }
            _sentenceInput.Text = string.Join(Environment.NewLine, sentences);
            _message.Text = $"Split into {sentences.Count} sentences. Review and click Add or ✨ AI phrased.";
        }
        catch (Exception error)
        {
            _message.Text = error.Message;
        }
        finally
        {
            _aiBusy = false;
            if (_aiSplitBtn is not null) _aiSplitBtn.Content = "✨ AI split";
            UpdateAddButtons();
        }
    }

    private async Task AddWithAiAsync()
    {
        if (_aiBusy) return;
        var parts = SentenceSplitter.Split(_sentenceInput.Text);
        if (parts.Count > 1)
        {
            var targetListId = _draft.SelectedListId;
            _aiBusy = true;
            UpdateAddButtons();
            try
            {
                var proposals = new List<string>();
                var rejected = new List<string>();
                for (var i = 0; i < parts.Count; i++)
                {
                    var part = parts[i];
                    if (!SentenceValidator.Validate(part).IsValid) { rejected.Add(part); continue; }
                    _message.Text = $"Phrasing {i + 1} / {parts.Count}…";
                    var groups = await _phraser.SuggestAsync(part);
                    var joined = string.Join('\n', groups);
                    proposals.Add(joined);
                }
                if (_draft.SelectedListId != targetListId) return;
                var added = 0;
                foreach (var proposal in proposals)
                    if (_draft.AddPhrasedSentence(proposal, select: false).IsValid) added++;
                if (added == 0) { _message.Text = "Could not add phrased sentences."; return; }
                ClearSentenceSelection();
                if (rejected.Count > 0) _sentenceInput.Text = string.Join(Environment.NewLine, rejected);
                _message.Text = rejected.Count > 0
                    ? $"Added {added} AI-phrased sentences; {rejected.Count} skipped."
                    : $"Added {added} AI-phrased sentences.";
            }
            catch (Exception error)
            {
                _message.Text = error.Message;
            }
            finally
            {
                _aiBusy = false;
                UpdateAddButtons();
            }
            return;
        }

        var original = parts.Count == 1 ? parts[0] : (_sentenceInput.Text ?? string.Empty);
        var singleListId = _draft.SelectedListId;
        var validation = SentenceValidator.Validate(original);
        if (!validation.IsValid) { _message.Text = validation.Error; return; }
        _aiBusy = true;
        UpdateAddButtons();
        var review = new SentenceReviewWindow(original, []);
        review.SetLoading();
        using var cancellation = new CancellationTokenSource();
        var token = cancellation.Token;
        void OnReviewClosed(object? _, EventArgs __) => cancellation.Cancel();
        review.Closed += OnReviewClosed;
        async Task LoadProposalAsync()
        {
            try
            {
                var groups = await _phraser.SuggestAsync(original, token);
                if (!token.IsCancellationRequested) review.SetProposal(groups);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception error)
            {
                if (!token.IsCancellationRequested) review.SetError(error.Message);
            }
        }
        review.RetryRequested += () => _ = LoadProposalAsync();
        try
        {
            var dialog = review.ShowDialog<string?>(this);
            _ = LoadProposalAsync();
            var accepted = await dialog;
            if (accepted is null) { _message.Text = "Suggestion canceled."; return; }
            if (_draft.SelectedListId != singleListId)
            {
                _message.Text = "The original list no longer exists. Sentence was not added.";
                return;
            }
            var result = _draft.AddPhrasedSentence(accepted, select: false);
            if (!result.IsValid) { _message.Text = result.Error; return; }
            ClearSentenceSelection();
        }
        catch (Exception error)
        {
            _message.Text = error.Message;
        }
        finally
        {
            review.Closed -= OnReviewClosed;
            _aiBusy = false;
            UpdateAddButtons();
        }
    }

    private void Refresh()
    {
        _refreshing = true;
        try
        {
            var settings = _controller.Settings;
            RenderStudyLists();
            if (!_displayEditsDirty)
            {
                _floatingDeck.ItemsSource = FlashcardDeckProjection.GetDeckSummaries(settings)
                    .Select(d => new ComboBoxItem { Content = d.Name, Tag = d.DeckKey }).ToArray();
                _floatingDeck.SelectedItem = _floatingDeck.Items.OfType<ComboBoxItem>().FirstOrDefault(i => i.Tag as string == settings.ActiveFlashcardDeckKey)
                    ?? _floatingDeck.Items.OfType<ComboBoxItem>().FirstOrDefault();
                _delay.Value = Math.Clamp(settings.PracticeAudioDelaySeconds, 1, 5);
                _writePen.IsChecked = settings.PenAction == FloatingPenAction.Writing;
                _listPen.IsChecked = !_writePen.IsChecked;
                _showSentence.IsChecked = settings.ShowSentenceOverlay;
                _showVocabulary.IsChecked = settings.ShowVocabularyCards;
                _showFlashcard.IsChecked = settings.ShowFloatingFlashcard;
                _fontSize.Text = settings.FontSize.ToString(System.Globalization.CultureInfo.InvariantCulture);
                _textColor.Text = settings.TextColor;
                _opacity.Text = settings.BackgroundOpacity.ToString(System.Globalization.CultureInfo.InvariantCulture);
                _voice.SelectedItem = _voice.Items.OfType<ComboBoxItem>().FirstOrDefault(i => i.Tag as string == settings.TtsVoice)
                    ?? _voice.Items.OfType<ComboBoxItem>().ElementAtOrDefault(1);
                _speed.Value = Math.Clamp(settings.TtsSpeed, 0.8, 1.2);
                _speedLabel.Text = $"{_speed.Value:0.00}×";
            }
            try
            {
                _launchAtLogin.IsChecked = _loginItems.IsEnabled();
                _loginStatus.Text = _loginItems.Status == MacLoginItemStatus.RequiresApproval
                    ? "Allow EnglishFloating in System Settings → General → Login Items."
                    : string.Empty;
            }
            catch (Exception error) { _loginStatus.Text = error.Message; }
            _loginStatus.IsVisible = !string.IsNullOrWhiteSpace(_loginStatus.Text);
        }
        finally { _refreshing = false; }
    }

    private static Button ActionButton(string label, Action action, string? styleClass = null)
    {
        var button = new Button { Content = label, Margin = new Thickness(0, 0, 8, 4) };
        if (styleClass is not null) button.Classes.Add(styleClass);
        button.Click += (_, _) => action();
        return button;
    }
}
