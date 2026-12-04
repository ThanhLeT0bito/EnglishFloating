using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows;
using PteFloatingSentence.Windows.Infrastructure;
using PteFloatingSentence.Mac.Infrastructure;

namespace PteFloatingSentence.Mac;

public sealed class SettingsWindow : Window
{
    private readonly MacAppController _controller;
    private readonly ISentencePhraser _phraser;
    private readonly Action<StudyList> _startPractice;
    private readonly Action _quit;
    private readonly MacKeychainApiKeyStore _keyStore;
    private readonly MacLoginItemRegistration _loginItems;
    private readonly ComboBox _lists = new() { MinWidth = 210 };
    private readonly ListBox _sentences = new() { MinHeight = 190 };
    private readonly TextBox _listName = new() { PlaceholderText = "List name" };
    private readonly TextBox _target = new() { PlaceholderText = "Daily target" };
    private readonly TextBox _sentenceInput = new() { PlaceholderText = "Type a sentence (up to 20 words)" };
    private readonly TextBlock _message = new() { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private readonly TextBlock _geminiStatus = new() { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private readonly TextBlock _loginStatus = new() { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private readonly TextBox _apiKey = new() { PasswordChar = '•', PlaceholderText = "Gemini API key" };
    private readonly CheckBox _launchAtLogin = new() { Content = "Launch EnglishFloating when I sign in" };
    private readonly CheckBox _showSentence = new() { Content = "Show floating sentence" };
    private readonly CheckBox _showVocabulary = new() { Content = "Show vocabulary cards" };
    private readonly CheckBox _showFlashcard = new() { Content = "Show floating flashcard" };
    private readonly TextBox _fontSize = new() { PlaceholderText = "Font size (12–96)" };
    private readonly TextBox _opacity = new() { PlaceholderText = "Background opacity (0–1)" };
    private readonly MacKeychainApiKeyStore _groqKeyStore;
    private readonly MacKeychainApiKeyStore _claudeKeyStore;
    private readonly ComboBox _voice = new() { MinWidth = 260 };
    private readonly Slider _speed = new() { Minimum = 0.8, Maximum = 1.2, TickFrequency = 0.05, IsSnapToTickEnabled = true, Width = 260 };
    private readonly TextBlock _speedLabel = new() { Foreground = Avalonia.Media.Brush.Parse("#FF94A3B8") };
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

    public SettingsWindow(MacAppController controller, ISentencePhraser phraser,
        MacKeychainApiKeyStore keyStore, MacLoginItemRegistration loginItems,
        Action<StudyList> startPractice, Action quit, IVocabularyExplainer? explainer = null,
        MacKeychainApiKeyStore? groqKeyStore = null, MacKeychainApiKeyStore? claudeKeyStore = null,
        Control? pteWritingPage = null,
        Control? roadmapPage = null, Control? grammarPage = null, Control? reviewPage = null)
    {
        _controller = controller;
        _phraser = phraser;
        _keyStore = keyStore;
        _groqKeyStore = groqKeyStore ?? new MacKeychainApiKeyStore(account: MacKeychainApiKeyStore.GroqAccount);
        _claudeKeyStore = claudeKeyStore ?? new MacKeychainApiKeyStore(account: MacKeychainApiKeyStore.ClaudeAccount);
        _voice.ItemsSource = Voices.Select(v => new ComboBoxItem { Content = v.Name, Tag = v.Id }).ToArray();
        _voice.SelectionChanged += (_, _) => { if (!_refreshing) _displayEditsDirty = true; };
        _speed.ValueChanged += (_, _) =>
        {
            _speedLabel.Text = $"{_speed.Value:0.00}×";
            if (!_refreshing) _displayEditsDirty = true;
        };
        _loginItems = loginItems;
        _startPractice = startPractice;
        _quit = quit;
        _selectedListId = controller.Settings.ActiveListId;
        _listName.TextChanging += (_, _) => { if (!_refreshing) _listEditsDirty = true; };
        _target.TextChanging += (_, _) => { if (!_refreshing) _listEditsDirty = true; };
        _fontSize.TextChanging += (_, _) => { if (!_refreshing) _displayEditsDirty = true; };
        _opacity.TextChanging += (_, _) => { if (!_refreshing) _displayEditsDirty = true; };
        foreach (var check in new[] { _showSentence, _showVocabulary, _showFlashcard })
        {
            check.IsCheckedChanged += (_, _) => { if (!_refreshing) _displayEditsDirty = true; };
        }
        Classes.Add("settings");
        Title = "Settings · EnglishFloating";
        Width = 820;
        Height = 660;
        MinWidth = 600;
        MinHeight = 480;

        var tabs = new TabControl
        {
            Classes = { "rail" },
            ItemsSource = new[]
            {
                new TabItem { Header = "Sentences", Content = BuildStudyListsPage() },
                new TabItem { Header = "Display", Content = BuildDisplayPage() },
                new TabItem { Header = "Practice", Content = BuildReviewPage() },
                new TabItem { Header = "Flashcards", Content = new FlashcardSettingsPage(controller, explainer) },
                new TabItem { Header = "PTE Writing", Content = pteWritingPage ?? new TextBlock { Text = "PTE Writing unavailable.", Margin = new Thickness(20) } },
                new TabItem { Header = "Roadmap", Content = roadmapPage ?? new TextBlock { Text = "Roadmap unavailable.", Margin = new Thickness(20) } },
                new TabItem { Header = "Grammar", Content = grammarPage ?? new TextBlock { Text = "Grammar unavailable.", Margin = new Thickness(20) } },
                new TabItem { Header = "Review", Content = reviewPage ?? new TextBlock { Text = "Review unavailable.", Margin = new Thickness(20) } },
                new TabItem { Header = "AI", Content = BuildGeminiPage() }
            }
        };
        tabs.Margin = new Thickness(16);
        tabs.Padding = new Thickness(14);
        tabs.Background = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#FF111827"));
        tabs.BorderBrush = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#FF334155"));
        tabs.BorderThickness = new Thickness(1);
        tabs.CornerRadius = new CornerRadius(12);
        Content = tabs;
        Closing += (_, e) =>
        {
            if (!ShouldHideInsteadOfClose(_allowClose, e.CloseReason)) return;
            e.Cancel = true;
            Hide();
        };
        _controller.Changed += (_, _) => Refresh();
        Refresh();
    }

    private Control BuildStudyListsPage()
    {
        var body = new StackPanel { Margin = new Thickness(18), Spacing = 10 };
        var top = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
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
        }));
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
        }));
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
        }));
        body.Children.Add(details);
        body.Children.Add(new TextBlock { Text = "Sentences", FontSize = 17 });
        _sentences.SelectionChanged += (_, _) =>
        {
            if (_refreshing) return;
            if (_sentences.SelectedItem is ListBoxItem item && item.Tag is Guid id)
                _sentenceInput.Text = SelectedList.Sentences.FirstOrDefault(sentence => sentence.Id == id)?.Text;
        };
        body.Children.Add(_sentences);
        body.Children.Add(_sentenceInput);
        var row = new WrapPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(ActionButton("Add", () =>
        {
            var draft = Draft();
            var result = draft.AddSentence(_sentenceInput.Text ?? string.Empty);
            if (!result.IsValid) { _message.Text = result.Error; return; }
            Save(draft);
            _sentenceInput.Text = string.Empty;
        }));
        row.Children.Add(ActionButton("Add with AI", async () => await AddWithAiAsync()));
        row.Children.Add(ActionButton("Update selected", () =>
        {
            var draft = Draft();
            if (_sentences.SelectedItem is ListBoxItem item && item.Tag is Guid id) draft.SelectSentence(id);
            var result = draft.UpdateSelectedSentence(_sentenceInput.Text ?? string.Empty);
            if (!result.IsValid) { _message.Text = result.Error; return; }
            Save(draft);
        }));
        row.Children.Add(ActionButton("Delete selected", () =>
        {
            if (_sentences.SelectedItem is not ListBoxItem item || item.Tag is not Guid id) return;
            var draft = Draft();
            draft.SelectSentence(id);
            draft.DeleteSelectedSentence();
            Save(draft);
            _sentenceInput.Text = string.Empty;
        }));
        body.Children.Add(row);
        body.Children.Add(_message);
        return new ScrollViewer { Content = body };
    }

    private Control BuildDisplayPage()
    {
        var body = new StackPanel { Margin = new Thickness(20), Spacing = 14 };
        body.Children.Add(new TextBlock { Text = "Floating overlays", FontSize = 20 });
        body.Children.Add(_showSentence);
        body.Children.Add(_showVocabulary);
        body.Children.Add(_showFlashcard);
        body.Children.Add(new TextBlock { Text = "Font size (12–96)", FontSize = 12, Foreground = Avalonia.Media.Brush.Parse("#FF94A3B8") });
        body.Children.Add(_fontSize);
        body.Children.Add(new TextBlock { Text = "Background opacity (0–1)", FontSize = 12, Foreground = Avalonia.Media.Brush.Parse("#FF94A3B8") });
        body.Children.Add(_opacity);
        body.Children.Add(new TextBlock { Text = "Voice & accent", FontSize = 12, Foreground = Avalonia.Media.Brush.Parse("#FF94A3B8") });
        body.Children.Add(_voice);
        body.Children.Add(new TextBlock { Text = "Playback speed (0.8–1.2)", FontSize = 12, Foreground = Avalonia.Media.Brush.Parse("#FF94A3B8") });
        var speedRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        speedRow.Children.Add(_speed);
        speedRow.Children.Add(_speedLabel);
        body.Children.Add(speedRow);
        body.Children.Add(_launchAtLogin);
        body.Children.Add(_loginStatus);
        body.Children.Add(ActionButton("Apply launch at login", () =>
        {
            try
            {
                _loginItems.SetEnabled(_launchAtLogin.IsChecked == true);
                _loginStatus.Text = _loginItems.IsEnabled() ? "Enabled." : "Disabled.";
            }
            catch (Exception error) { _loginStatus.Text = error.Message; }
        }));
        body.Children.Add(ActionButton("Apply display preferences", () =>
        {
            if (!double.TryParse(_fontSize.Text, out var fontSize) || fontSize is < 12 or > 96 ||
                !double.TryParse(_opacity.Text, out var opacity) || opacity is < 0 or > 1)
            {
                _message.Text = "Font size must be 12–96 and opacity 0–1.";
                return;
            }
            _controller.Update(_controller.Settings with
            {
                ShowSentenceOverlay = _showSentence.IsChecked == true,
                ShowVocabularyCards = _showVocabulary.IsChecked == true,
                ShowFloatingFlashcard = _showFlashcard.IsChecked == true,
                FontSize = fontSize,
                BackgroundOpacity = opacity,
                TtsVoice = (_voice.SelectedItem as ComboBoxItem)?.Tag as string ?? _controller.Settings.TtsVoice,
                TtsSpeed = Math.Round(_speed.Value, 2)
            });
            _displayEditsDirty = false;
            Refresh();
        }));
        body.Children.Add(ActionButton("Quit EnglishFloating", _quit));
        return new ScrollViewer { Content = body, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
    }

    public void AllowClose() => _allowClose = true;

    // Cmd+Q, Dock → Quit, logout and restart must never be blocked by the hide-on-close behavior.
    public static bool ShouldHideInsteadOfClose(bool allowClose, WindowCloseReason reason) =>
        !allowClose && reason is not (WindowCloseReason.ApplicationShutdown or WindowCloseReason.OSShutdown);

    private Control BuildGeminiPage() => new ScrollViewer
    {
        Content = new AiSettingsPage(_controller, new Dictionary<AiProvider, MacKeychainApiKeyStore>
        {
            [AiProvider.Gemini] = _keyStore,
            [AiProvider.Groq] = _groqKeyStore,
            [AiProvider.Claude] = _claudeKeyStore
        })
    };

    private Control BuildReviewPage()
    {
        var body = new StackPanel { Margin = new Thickness(20), Spacing = 10 };
        body.Children.Add(new TextBlock { Text = "Review practice", FontSize = 20 });
        body.Children.Add(new TextBlock { Text = "Select a study list, then type each hidden word in the floating practice window." });
        var modeText = new RadioButton { Content = "Text hints (fill in the blanks)", GroupName = "practice-mode", IsChecked = _controller.Settings.PracticeMode == PracticeMode.TextHints };
        var modeListen = new RadioButton { Content = "Listen and write (audio dictation)", GroupName = "practice-mode", IsChecked = _controller.Settings.PracticeMode == PracticeMode.ListenAndWrite };
        modeText.IsCheckedChanged += (_, _) => { if (modeText.IsChecked == true) _controller.Update(_controller.Settings with { PracticeMode = PracticeMode.TextHints }); };
        modeListen.IsCheckedChanged += (_, _) => { if (modeListen.IsChecked == true) _controller.Update(_controller.Settings with { PracticeMode = PracticeMode.ListenAndWrite }); };
        body.Children.Add(new TextBlock { Text = "Practice mode", FontWeight = Avalonia.Media.FontWeight.SemiBold, Foreground = Avalonia.Media.Brush.Parse("#FF38BDF8") });
        body.Children.Add(modeText);
        body.Children.Add(modeListen);
        var delaySlider = new Slider { Minimum = 1, Maximum = 5, TickFrequency = 1, IsSnapToTickEnabled = true, Width = 220, Value = Math.Clamp(_controller.Settings.PracticeAudioDelaySeconds, 1, 5) };
        var delayLabel = new TextBlock { Text = $"{(int)delaySlider.Value}s", VerticalAlignment = VerticalAlignment.Center, Foreground = Avalonia.Media.Brush.Parse("#FF94A3B8") };
        delaySlider.ValueChanged += (_, _) =>
        {
            var sec = (int)Math.Round(delaySlider.Value);
            delayLabel.Text = $"{sec}s";
            _controller.Update(_controller.Settings with { PracticeAudioDelaySeconds = sec });
        };
        body.Children.Add(new TextBlock { Text = "Audio delay before playback (1–5s)", FontSize = 12, Foreground = Avalonia.Media.Brush.Parse("#FF94A3B8") });
        var delayRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        delayRow.Children.Add(delaySlider);
        delayRow.Children.Add(delayLabel);
        body.Children.Add(delayRow);
        body.Children.Add(ActionButton("Start selected list", () =>
        {
            var list = SelectedList;
            if (list.Sentences.Count == 0) { _message.Text = "Add sentences to this list first."; return; }
            _startPractice(list);
        }));
        body.Children.Add(ActionButton("Reset completed sentences", () =>
        {
            var selected = SelectedList;
            var reset = selected with { Sentences = selected.Sentences.Select(sentence => sentence with { IsCompleted = false }).ToArray() };
            _controller.Update(_controller.Settings with
            {
                StudyLists = _controller.Settings.StudyLists.Select(list => list.Id == selected.Id ? reset : list).ToArray()
            });
        }));
        return body;
    }

    private async Task AddWithAiAsync()
    {
        var original = _sentenceInput.Text ?? string.Empty;
        var targetListId = _selectedListId;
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
            if (!_controller.Settings.StudyLists.Any(list => list.Id == targetListId))
            {
                _message.Text = "The original list no longer exists. Sentence was not added.";
                return;
            }
            var draft = Draft();
            draft.SelectList(targetListId);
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
        if (result.IsValid)
        {
            Refresh();
        }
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
                _geminiStatus.Text = _keyStore.Load() is null ? "No key configured." : "Key configured.";
            }
            catch (Exception error) { _geminiStatus.Text = error.Message; }
        }
        finally { _refreshing = false; }
    }

    private static Button ActionButton(string label, Action action)
    {
        var button = new Button { Content = label, Margin = new Thickness(2) };
        button.Click += (_, _) => action();
        return button;
    }
}
