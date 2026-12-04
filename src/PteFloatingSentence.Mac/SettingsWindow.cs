using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows;
using PteFloatingSentence.Windows.Infrastructure;
using PteFloatingSentence.Mac.Infrastructure;

namespace PteFloatingSentence.Mac;

public sealed class SettingsWindow : Window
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

    private readonly ComboBox _lists = new() { MinWidth = 210 };
    private readonly ListBox _sentences = new() { MinHeight = 200 };
    private readonly TextBox _listName = new() { PlaceholderText = "List name" };
    private readonly TextBox _target = new() { PlaceholderText = "Daily target" };
    private readonly TextBox _sentenceInput = new()
    {
        PlaceholderText = "Type or paste one or many sentences (up to 20 words each)",
        AcceptsReturn = true,
        TextWrapping = TextWrapping.Wrap,
        MinHeight = 64,
        VerticalContentAlignment = VerticalAlignment.Top
    };
    private readonly TextBlock _message = new() { TextWrapping = TextWrapping.Wrap, Foreground = TextMuted };
    private readonly TextBlock _loginStatus = new() { TextWrapping = TextWrapping.Wrap, Foreground = TextMuted };
    private readonly CheckBox _launchAtLogin = new() { Content = "Launch EnglishFloating when I sign in" };
    private readonly CheckBox _showSentence = new() { Content = "Show floating sentence" };
    private readonly CheckBox _showVocabulary = new() { Content = "Show vocabulary cards" };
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
    private readonly ContentControl _pageHost = new();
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

    private Guid _selectedListId;
    private bool _refreshing;
    private bool _listEditsDirty;
    private bool _displayEditsDirty;
    private bool _allowClose;

    public int PageCount => _pages.Count;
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
        ISentenceSplitter? splitter = null)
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
        _selectedListId = controller.Settings.ActiveListId;

        _voice.ItemsSource = Voices.Select(v => new ComboBoxItem { Content = v.Name, Tag = v.Id }).ToArray();
        _voice.SelectionChanged += (_, _) => { if (!_refreshing) _displayEditsDirty = true; };
        _speed.ValueChanged += (_, _) =>
        {
            _speedLabel.Text = $"{_speed.Value:0.00}×";
            if (!_refreshing) _displayEditsDirty = true;
        };
        _listName.TextChanging += (_, _) => { if (!_refreshing) _listEditsDirty = true; };
        _target.TextChanging += (_, _) => { if (!_refreshing) _listEditsDirty = true; };
        _fontSize.TextChanging += (_, _) => { if (!_refreshing) _displayEditsDirty = true; };
        _textColor.TextChanging += (_, _) => { if (!_refreshing) _displayEditsDirty = true; };
        _opacity.TextChanging += (_, _) => { if (!_refreshing) _displayEditsDirty = true; };
        foreach (var check in new[] { _showSentence, _showVocabulary, _showFlashcard })
            check.IsCheckedChanged += (_, _) => { if (!_refreshing) _displayEditsDirty = true; };

        Classes.Add("settings");
        Title = "Settings · PTE Floating Sentence";
        Width = 1020;
        Height = 720;
        MinWidth = 820;
        MinHeight = 560;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var navList = new StackPanel { Spacing = 2 };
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
        AddPage(SettingsPageId.Sentences, "Sentences", "Sentences", "Manage study lists and paste or add practice sentences", BuildStudyListsPage());
        AddPage(SettingsPageId.Practice, "Practice", "Practice", "Configure practice mode, audio delay, and start a session", BuildReviewPage());
        AddPage(SettingsPageId.Flashcards, "Flashcards", "Flashcards", "Create decks, add cards, and manage your floating flashcard", new FlashcardSettingsPage(controller, explainer));
        AddPage(SettingsPageId.Review, "Review", "Review", "Review recorded writing mistakes and progress", reviewPage ?? new TextBlock { Text = "Review unavailable.", Margin = new Thickness(20) });

        AddGroup("WRITING & GRAMMAR");
        AddPage(SettingsPageId.Roadmap, "Roadmap", "Roadmap", "A 6-stage path from basic sentences to PTE Writing", roadmapPage ?? new RoadmapSettingsPage(controller, SelectPage));
        AddPage(SettingsPageId.PteWriting, "PTE Writing", "PTE Writing", "Practice PTE situations with AI review and saved history", pteWritingPage ?? new TextBlock { Text = "PTE Writing unavailable.", Margin = new Thickness(20) });
        AddPage(SettingsPageId.Grammar, "Grammar", "Grammar", "Study core grammar rules and practice with quizzes", grammarPage ?? new TextBlock { Text = "Grammar unavailable.", Margin = new Thickness(20) });

        AddGroup("APP");
        AddPage(SettingsPageId.Display, "Display", "Display", "Floating overlays, typography, voice, audio cache, and startup", BuildDisplayPage());
        AddPage(SettingsPageId.Ai, "AI", "AI Provider", "Choose Gemini, Groq, or Claude and manage Keychain API keys", BuildAiPage());

        // Left navigation rail card
        var railHeader = new StackPanel { Margin = new Thickness(6, 4, 6, 16) };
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
        var pageHeader = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
        pageHeader.Children.Add(_pageTitle);
        pageHeader.Children.Add(_pageSubtitle);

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
            Margin = new Thickness(16),
            ColumnDefinitions = new ColumnDefinitions("220,16,*")
        };
        root.Children.Add(railCard);
        Grid.SetColumn(mainCard, 2);
        root.Children.Add(mainCard);
        Content = root;

        Closing += (_, e) =>
        {
            if (!ShouldHideInsteadOfClose(_allowClose, e.CloseReason)) return;
            e.Cancel = true;
            Hide();
        };
        _controller.Changed += (_, _) => Refresh();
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
        if (id == SettingsPageId.Display) UpdateCacheLabel();
    }

    private Control BuildStudyListsPage()
    {
        var body = new StackPanel { Spacing = 10, Margin = new Thickness(0, 0, 4, 0) };
        var top = new WrapPanel { Orientation = Orientation.Horizontal };
        _lists.Margin = new Thickness(0, 0, 8, 4);
        _lists.SelectionChanged += (_, _) =>
        {
            if (_refreshing || _lists.SelectedItem is not ComboBoxItem item || item.Tag is not Guid id) return;
            _selectedListId = id;
            _listEditsDirty = false;
            _sentenceInput.Text = string.Empty;
            Refresh();
        };
        top.Children.Add(_lists);
        top.Children.Add(ActionButton("New list", () =>
        {
            var draft = Draft();
            _selectedListId = draft.CreateList().Id;
            _listEditsDirty = false;
            Save(draft);
        }, "secondary"));
        top.Children.Add(ActionButton("Use this list", () =>
        {
            var draft = Draft();
            draft.MakeSelectedListActive();
            Save(draft);
        }));
        top.Children.Add(ActionButton("Delete list", () =>
        {
            var draft = Draft();
            var result = draft.DeleteSelectedList();
            if (!result.IsValid) { _message.Text = result.Error; return; }
            _selectedListId = draft.SelectedListId;
            _listEditsDirty = false;
            Save(draft);
        }, "danger"));
        body.Children.Add(top);

        var details = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        _listName.Width = 250;
        _target.Width = 115;
        details.Children.Add(_listName);
        details.Children.Add(_target);
        details.Children.Add(ActionButton("Save list", () =>
        {
            if (!int.TryParse(_target.Text, out var target)) { _message.Text = "Enter a valid daily target."; return; }
            var draft = Draft();
            draft.UpdateSelectedList(_listName.Text?.Trim() ?? string.Empty, target);
            _listEditsDirty = false;
            Save(draft);
        }, "secondary"));
        body.Children.Add(details);

        body.Children.Add(new TextBlock { Text = "Sentences", FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = AccentText });
        _sentences.SelectionChanged += (_, _) =>
        {
            if (_refreshing) return;
            if (_sentences.SelectedItem is ListBoxItem item && item.Tag is Guid id)
                _sentenceInput.Text = SelectedList.Sentences.FirstOrDefault(sentence => sentence.Id == id)?.Text;
        };
        body.Children.Add(_sentences);
        _sentenceInput.TextChanged += (_, _) => UpdateAddButtons();
        body.Children.Add(_sentenceInput);

        var row = new WrapPanel { Orientation = Orientation.Horizontal };
        _addBtn = ActionButton("Add", () =>
        {
            var raw = _sentenceInput.Text ?? string.Empty;
            var parts = SentenceSplitter.Split(raw);
            if (parts.Count == 0) { _message.Text = "Enter at least one sentence."; return; }
            var draft = Draft();
            var added = 0;
            string? firstError = null;
            foreach (var part in parts)
            {
                var r = draft.AddSentence(part);
                if (r.IsValid) added++;
                else firstError ??= r.Error;
            }
            if (added == 0) { _message.Text = firstError ?? "Could not add sentence."; return; }
            Save(draft);
            _message.Text = added == 1 ? "Added 1 sentence." : $"Added {added} sentences.";
            _sentenceInput.Text = string.Empty;
        });
        row.Children.Add(_addBtn);
        _addWithAiBtn = ActionButton("✨ AI phrased", async () => await AddWithAiAsync(), "secondary");
        row.Children.Add(_addWithAiBtn);
        _aiSplitBtn = ActionButton("✨ AI split", async () => await SplitWithAiAsync(), "secondary");
        row.Children.Add(_aiSplitBtn);
        row.Children.Add(ActionButton("Update selected", () =>
        {
            var draft = Draft();
            if (_sentences.SelectedItem is ListBoxItem item && item.Tag is Guid id) draft.SelectSentence(id);
            var result = draft.UpdateSelectedSentence(_sentenceInput.Text ?? string.Empty);
            if (!result.IsValid) { _message.Text = result.Error; return; }
            Save(draft);
        }, "secondary"));
        row.Children.Add(ActionButton("Delete selected", () =>
        {
            if (_sentences.SelectedItem is not ListBoxItem item || item.Tag is not Guid id) return;
            var draft = Draft();
            draft.SelectSentence(id);
            draft.DeleteSelectedSentence();
            Save(draft);
            _sentenceInput.Text = string.Empty;
        }, "danger"));
        body.Children.Add(row);
        body.Children.Add(_message);
        return new ScrollViewer { Content = body, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
    }

    private Control BuildDisplayPage()
    {
        var body = new StackPanel { Spacing = 12, Margin = new Thickness(0, 0, 4, 0) };
        body.Children.Add(new TextBlock { Text = "Floating overlays", FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = AccentText });
        body.Children.Add(_showSentence);
        body.Children.Add(_showVocabulary);
        body.Children.Add(_showFlashcard);

        body.Children.Add(new TextBlock { Text = "Typography & background", FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = AccentText, Margin = new Thickness(0, 6, 0, 0) });
        body.Children.Add(new TextBlock { Text = "Font size (12–96)", FontSize = 12, Foreground = TextMuted });
        body.Children.Add(_fontSize);

        body.Children.Add(new TextBlock { Text = "Text color (hex)", FontSize = 12, Foreground = TextMuted });
        var colorRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        colorRow.Children.Add(_textColor);
        foreach (var (label, hex) in new[] { ("White", "#FFFFFF"), ("Sky", "#38BDF8"), ("Mint", "#34D399"), ("Amber", "#FBBF24") })
        {
            var h = hex;
            colorRow.Children.Add(ActionButton(label, () => { _textColor.Text = h; _displayEditsDirty = true; }, "secondary"));
        }
        body.Children.Add(colorRow);

        body.Children.Add(new TextBlock { Text = "Background opacity (0–1)", FontSize = 12, Foreground = TextMuted });
        body.Children.Add(_opacity);

        body.Children.Add(new TextBlock { Text = "Voice & audio", FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = AccentText, Margin = new Thickness(0, 6, 0, 0) });
        body.Children.Add(new TextBlock { Text = "Voice & accent", FontSize = 12, Foreground = TextMuted });
        body.Children.Add(_voice);
        body.Children.Add(new TextBlock { Text = "Playback speed (0.8–1.2)", FontSize = 12, Foreground = TextMuted });
        var speedRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        speedRow.Children.Add(_speed);
        speedRow.Children.Add(_speedLabel);
        body.Children.Add(speedRow);

        var cacheRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        cacheRow.Children.Add(_cacheLabel);
        cacheRow.Children.Add(ActionButton("Clear audio cache", () =>
        {
            _audioCache.ClearCache();
            UpdateCacheLabel();
        }, "secondary"));
        body.Children.Add(cacheRow);

        body.Children.Add(new TextBlock { Text = "Startup & app", FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = AccentText, Margin = new Thickness(0, 6, 0, 0) });
        body.Children.Add(_launchAtLogin);
        body.Children.Add(_loginStatus);

        var actions = new WrapPanel { Orientation = Orientation.Horizontal };
        actions.Children.Add(ActionButton("Apply display preferences", () =>
        {
            if (!double.TryParse(_fontSize.Text, out var fontSize) || fontSize is < 12 or > 96 ||
                !double.TryParse(_opacity.Text, out var opacity) || opacity is < 0 or > 1)
            {
                _message.Text = "Font size must be 12–96 and opacity 0–1.";
                return;
            }
            var colorText = string.IsNullOrWhiteSpace(_textColor.Text) ? AppSettings.Default.TextColor : _textColor.Text.Trim();
            _controller.Update(_controller.Settings with
            {
                ShowSentenceOverlay = _showSentence.IsChecked == true,
                ShowVocabularyCards = _showVocabulary.IsChecked == true,
                ShowFloatingFlashcard = _showFlashcard.IsChecked == true,
                FontSize = fontSize,
                TextColor = colorText,
                BackgroundOpacity = opacity,
                TtsVoice = (_voice.SelectedItem as ComboBoxItem)?.Tag as string ?? _controller.Settings.TtsVoice,
                TtsSpeed = Math.Round(_speed.Value, 2)
            });
            _displayEditsDirty = false;
            Refresh();
        }));
        actions.Children.Add(ActionButton("Apply launch at login", () =>
        {
            try
            {
                _loginItems.SetEnabled(_launchAtLogin.IsChecked == true);
                _loginStatus.Text = _loginItems.IsEnabled() ? "Enabled." : "Disabled.";
            }
            catch (Exception error) { _loginStatus.Text = error.Message; }
        }, "secondary"));
        actions.Children.Add(ActionButton("Quit EnglishFloating", _quit, "danger"));
        body.Children.Add(actions);

        UpdateCacheLabel();
        return new ScrollViewer { Content = body, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
    }

    private void UpdateCacheLabel()
    {
        try
        {
            var mb = _audioCache.GetTotalCacheSizeBytes() / (1024.0 * 1024.0);
            _cacheLabel.Text = $"Offline audio cache: {mb:0.00} MB / 20 MB";
        }
        catch { _cacheLabel.Text = "Offline audio cache: unavailable"; }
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

    private Control BuildReviewPage()
    {
        var body = new StackPanel { Spacing = 12, Margin = new Thickness(0, 0, 4, 0) };
        body.Children.Add(new TextBlock { Text = "Select a study list in Sentences, then start floating practice below.", Foreground = TextMuted, TextWrapping = TextWrapping.Wrap });

        var modeText = new RadioButton { Content = "Text hints (fill in the blanks)", GroupName = "practice-mode", IsChecked = _controller.Settings.PracticeMode == PracticeMode.TextHints };
        var modeListen = new RadioButton { Content = "Listen and write (all words hidden + audio)", GroupName = "practice-mode", IsChecked = _controller.Settings.PracticeMode == PracticeMode.ListenAndWrite };
        modeText.IsCheckedChanged += (_, _) => { if (modeText.IsChecked == true) _controller.Update(_controller.Settings with { PracticeMode = PracticeMode.TextHints }); };
        modeListen.IsCheckedChanged += (_, _) => { if (modeListen.IsChecked == true) _controller.Update(_controller.Settings with { PracticeMode = PracticeMode.ListenAndWrite }); };

        body.Children.Add(new TextBlock { Text = "Practice mode", FontWeight = FontWeight.SemiBold, Foreground = AccentText });
        body.Children.Add(modeText);
        body.Children.Add(modeListen);

        var delaySlider = new Slider { Minimum = 1, Maximum = 5, TickFrequency = 1, IsSnapToTickEnabled = true, Width = 220, Value = Math.Clamp(_controller.Settings.PracticeAudioDelaySeconds, 1, 5) };
        var delayLabel = new TextBlock { Text = $"{(int)delaySlider.Value}s", VerticalAlignment = VerticalAlignment.Center, Foreground = TextMuted };
        delaySlider.ValueChanged += (_, _) =>
        {
            var sec = (int)Math.Round(delaySlider.Value);
            delayLabel.Text = $"{sec}s";
            _controller.Update(_controller.Settings with { PracticeAudioDelaySeconds = sec });
        };
        body.Children.Add(new TextBlock { Text = "Audio delay before playback (1–5s)", FontSize = 12, Foreground = TextMuted });
        var delayRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        delayRow.Children.Add(delaySlider);
        delayRow.Children.Add(delayLabel);
        body.Children.Add(delayRow);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        actions.Children.Add(ActionButton("Start selected list", () =>
        {
            var list = SelectedList;
            if (list.Sentences.Count == 0) { _message.Text = "Add sentences to this list first."; return; }
            _startPractice(list);
        }));
        actions.Children.Add(ActionButton("Reset completed sentences", () =>
        {
            var selected = SelectedList;
            var reset = selected with { Sentences = selected.Sentences.Select(sentence => sentence with { IsCompleted = false }).ToArray() };
            _controller.Update(_controller.Settings with
            {
                StudyLists = _controller.Settings.StudyLists.Select(list => list.Id == selected.Id ? reset : list).ToArray()
            });
        }, "secondary"));
        body.Children.Add(actions);
        return new ScrollViewer { Content = body, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
    }

    private void UpdateAddButtons()
    {
        var count = SentenceSplitter.Split(_sentenceInput.Text).Count;
        if (_addBtn is not null)
        {
            _addBtn.Content = count > 1 ? $"Add ({count})" : "Add";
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
            var targetListId = _selectedListId;
            _aiBusy = true;
            UpdateAddButtons();
            try
            {
                var draft = Draft();
                draft.SelectList(targetListId);
                var added = 0;
                for (var i = 0; i < parts.Count; i++)
                {
                    var part = parts[i];
                    if (!SentenceValidator.Validate(part).IsValid) continue;
                    _message.Text = $"Phrasing {i + 1} / {parts.Count}…";
                    var groups = await _phraser.SuggestAsync(part);
                    var joined = string.Join(" | ", groups);
                    if (draft.AddPhrasedSentence(joined).IsValid) added++;
                }
                if (added == 0) { _message.Text = "Could not add phrased sentences."; return; }
                Save(draft);
                _message.Text = $"Added {added} AI-phrased sentences.";
                _sentenceInput.Text = string.Empty;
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
        var singleListId = _selectedListId;
        var validation = SentenceValidator.Validate(original);
        if (!validation.IsValid) { _message.Text = validation.Error; return; }
        var review = new SentenceReviewWindow(original, []);
        review.SetLoading();
        using var cancellation = new CancellationTokenSource();
        review.Closed += (_, _) => cancellation.Cancel();
        try
        {
            var dialog = review.ShowDialog<string?>(this);
            try
            {
                var groups = await _phraser.SuggestAsync(original, cancellation.Token);
                if (!cancellation.IsCancellationRequested) review.SetProposal(groups);
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
            catch (Exception error)
            {
                if (!cancellation.IsCancellationRequested) review.SetError(error.Message);
            }
            var accepted = await dialog;
            if (accepted is null) { _message.Text = "Suggestion canceled."; return; }
            if (!_controller.Settings.StudyLists.Any(list => list.Id == singleListId))
            {
                _message.Text = "The original list no longer exists. Sentence was not added.";
                return;
            }
            var draft = Draft();
            draft.SelectList(singleListId);
            var result = draft.AddPhrasedSentence(accepted);
            if (!result.IsValid) { _message.Text = result.Error; return; }
            Save(draft);
            _sentenceInput.Text = string.Empty;
        }
        catch (Exception error)
        {
            _message.Text = error.Message;
        }
    }

    private StudyList SelectedList =>
        _controller.Settings.StudyLists.FirstOrDefault(list => list.Id == _selectedListId) ?? _controller.ActiveList;

    private StudyListDraft Draft()
    {
        var draft = new StudyListDraft(_controller.Settings, _controller.Update);
        draft.SelectList(_selectedListId);
        return draft;
    }

    private void Save(StudyListDraft draft)
    {
        var result = draft.Save();
        _message.Text = result.IsValid ? "Saved." : result.Error;
        if (result.IsValid) Refresh();
    }

    private void Refresh()
    {
        var selectedSentenceId = (_sentences.SelectedItem as ListBoxItem)?.Tag as Guid?;
        _refreshing = true;
        try
        {
            var settings = _controller.Settings;
            if (!settings.StudyLists.Any(list => list.Id == _selectedListId))
            {
                _selectedListId = settings.ActiveListId;
                _listEditsDirty = false;
            }
            _lists.ItemsSource = settings.StudyLists.Select(list => new ComboBoxItem
            {
                Content = list.Name + (list.Id == settings.ActiveListId ? " ✓" : string.Empty),
                Tag = list.Id
            }).ToArray();
            _lists.SelectedItem = _lists.Items.OfType<ComboBoxItem>().FirstOrDefault(item => item.Tag is Guid id && id == _selectedListId);
            var selected = SelectedList;
            if (!_listEditsDirty)
            {
                _listName.Text = selected.Name;
                _target.Text = selected.TargetSentenceCount.ToString();
            }
            _sentences.ItemsSource = selected.Sentences.Select((sentence, index) => new ListBoxItem
            {
                Content = $"{index + 1}. {SentencePhrasing.GetDisplayText(sentence.Text, sentence.PhraseBreakAfterWordIndices)}",
                Tag = sentence.Id
            }).ToArray();
            _sentences.SelectedItem = _sentences.Items.OfType<ListBoxItem>()
                .FirstOrDefault(item => item.Tag is Guid id && id == selectedSentenceId);
            if (!_displayEditsDirty)
            {
                _showSentence.IsChecked = settings.ShowSentenceOverlay;
                _showVocabulary.IsChecked = settings.ShowVocabularyCards;
                _showFlashcard.IsChecked = settings.ShowFloatingFlashcard;
                _fontSize.Text = settings.FontSize.ToString();
                _textColor.Text = settings.TextColor;
                _opacity.Text = settings.BackgroundOpacity.ToString();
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
