using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Mac;

public sealed class SentenceWindow : Window
{
    private static readonly Cursor IbeamCursor = new(StandardCursorType.Ibeam);
    private static readonly Cursor ArrowCursor = new(StandardCursorType.Arrow);
    private readonly MacAppController _controller;
    private readonly VocabularyWorkflow _vocabulary;
    private readonly SelectableTextBlock _sentence = new() { TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };
    private readonly TextBlock _progress = new() { FontSize = 12, Foreground = Brushes.LightGray, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly StackPanel _vocabularyCards = new() { Spacing = 5 };
    private Guid? _highlightedItem;
    private readonly Button _pen = new() { Content = "✎", Classes = { "icon" } };
    private readonly Button _previous = new() { Content = "‹" };
    private readonly Button _next = new() { Content = "›" };
    private readonly ISentenceAudioPlayback? _audio;
    private readonly Button _audioButton = new() { Content = "🔊", Classes = { "icon" }, Margin = new Thickness(4, 0, 0, 0) };
    private readonly Border _surface;
    private readonly Border _cardBackground;
    private readonly DispatcherTimer _positionSaveTimer;

    public SentenceWindow(MacAppController controller, VocabularyWorkflow vocabulary, Action openSettings,
        ISentenceAudioPlayback? audio = null, Action? startPractice = null, Action? quit = null, Action? startWriting = null, Action? dailyPlan = null)
    {
        _controller = controller;
        _audio = audio;
        _vocabulary = vocabulary;
        Title = "EnglishFloating sentence";
        Topmost = true;
        ShowInTaskbar = false;
        CanResize = false;
        WindowDecorations = Avalonia.Controls.WindowDecorations.None;
        MinWidth = 420;
        MaxWidth = 1040;
        MinHeight = 75;
        MaxHeight = 600;
        SizeToContent = SizeToContent.WidthAndHeight;
        Background = Brushes.Transparent;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];

        var menu = new Button { Content = "⚙", Classes = { "icon" }, Margin = new Thickness(4, 0, 0, 0) };
        ToolTip.SetTip(menu, "Settings");
        menu.Click += (_, _) => openSettings();
        _previous.Classes.Add("circle");
        _next.Classes.Add("circle");
        _previous.Margin = new Thickness(6, 0, 8, 0);
        _next.Margin = new Thickness(8, 0, 6, 0);
        _previous.VerticalAlignment = VerticalAlignment.Center;
        _next.VerticalAlignment = VerticalAlignment.Center;
        _previous.Click += (_, _) => _controller.MoveCurrentSentence(-1);
        _next.Click += (_, _) => _controller.MoveCurrentSentence(1);

        var progressRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 6, 0, 0)
        };
        _progress.VerticalAlignment = VerticalAlignment.Center;
        _progress.Foreground = new SolidColorBrush(Color.Parse("#FF9CA3AF"));
        progressRow.Children.Add(_progress);
        Action<AudioPlaybackState>? audioStateChanged = null;
        if (_audio is not null)
        {
            ToolTip.SetTip(_audioButton, "Play audio (TTS)");
            _audioButton.Click += async (_, _) =>
            {
                try
                {
                    if (_controller.CurrentSentence is not { } sentence) return;
                    var settings = _controller.Settings;
                    await _audio.ToggleAsync(SentencePhrasing.GetDisplayText(sentence.Text, sentence.PhraseBreakAfterWordIndices), settings.TtsVoice, settings.TtsSpeed);
                }
                catch { /* playback errors are surfaced via AudioPlaybackState */ }
            };
            audioStateChanged = state => Dispatcher.UIThread.Post(() =>
            {
                _audioButton.Content = state.IsLoading ? "…" : state.IsPlaying ? "⏹" : "🔊";
                ToolTip.SetTip(_audioButton, state.Error ?? "Play audio (TTS)");
            });
            _audio.StateChanged += audioStateChanged;
            progressRow.Children.Add(_audioButton);
        }
        if (startWriting != null && startPractice != null)
        {
            _pen.Click += (_, _) =>
            {
                if (_controller.Settings.PenAction == FloatingPenAction.ListPractice) startPractice();
                else startWriting();
            };
            progressRow.Children.Add(_pen);
        }
        progressRow.Children.Add(menu);

        var cardContent = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        cardContent.Children.Add(_sentence);
        cardContent.Children.Add(progressRow);
        _sentence.MaxWidth = 900;

        // Blue-to-teal gradient frame, like the Windows card; the fill inside follows the opacity setting.
        _cardBackground = new Border
        {
            Padding = new Thickness(18, 10),
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(2),
            VerticalAlignment = VerticalAlignment.Center,
            BorderBrush = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(Color.Parse("#FF3B82F6"), 0),
                    new GradientStop(Color.Parse("#FF5EEAD4"), 1)
                }
            },
            Child = cardContent
        };
        var card = _cardBackground;

        _vocabularyCards.Margin = new Thickness(0, 8, 0, 0);
        var centerContent = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
        centerContent.Children.Add(card);
        centerContent.Children.Add(new ScrollViewer
        {
            Content = _vocabularyCards,
            MaxHeight = 380,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled
        });
        _sentence.PointerReleased += (_, e) => Dispatcher.UIThread.Post(async () =>
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(_sentence.SelectedText))
                    await AddSelectedVocabularyAsync();
                else
                    FocusVocabularyAtPointer(e);
            }
            catch { /* errors handled in workflow */ }
        }, DispatcherPriority.Background);
        _sentence.DoubleTapped += (_, _) => Dispatcher.UIThread.Post(async () =>
        {
            try { await AddSelectedVocabularyAsync(); }
            catch { /* errors handled in workflow */ }
        }, DispatcherPriority.Background);
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        row.Children.Add(_previous);
        var center = new ScrollViewer
        {
            Content = centerContent,
            MaxHeight = 520,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled
        };
        Grid.SetColumn(center, 1);
        row.Children.Add(center);
        Grid.SetColumn(_next, 2);
        row.Children.Add(_next);

        _surface = new Border { Background = Brushes.Transparent, Child = row };
        _surface.ContextMenu = OverlayMenu.Create(("Start Practice", startPractice), ("Daily Plan", dailyPlan), ("Start Writing", startWriting),
            ("Settings", openSettings), ("Exit", quit));
        // Drag the window from anywhere on the card except the selectable sentence text.
        card.PointerPressed += (_, e) =>
        {
            if (e.Source is Visual source && source.FindAncestorOfType<SelectableTextBlock>(true) is not null) return;
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
                BeginMoveDrag(e);
        };
        Content = _surface;
        void OnControllerChanged(object? _, EventArgs __) => Render();
        _controller.Changed += OnControllerChanged;
        // Persist only after dragging settles; saving on every pixel re-rendered every window.
        _positionSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _positionSaveTimer.Tick += (_, _) =>
        {
            _positionSaveTimer.Stop();
            var settings = _controller.Settings;
            if (settings.Left != Position.X || settings.Top != Position.Y)
                _controller.Update(settings with { Left = Position.X, Top = Position.Y });
        };
        PositionChanged += (_, _) =>
        {
            _positionSaveTimer.Stop();
            _positionSaveTimer.Start();
        };
        PointerEntered += (_, _) => SetNavVisible(true);
        PointerExited += (_, _) => SetNavVisible(false);
        Closing += (_, e) =>
        {
            if (e.CloseReason != WindowCloseReason.WindowClosing) return;
            e.Cancel = true;
            Hide();
        };
        Closed += (_, _) =>
        {
            _positionSaveTimer.Stop();
            _controller.Changed -= OnControllerChanged;
            if (_audio is not null && audioStateChanged is not null) _audio.StateChanged -= audioStateChanged;
        };
        MacWindowSpaces.Attach(this);
        Render();
    }

    public void Render()
    {
        var settings = _controller.Settings;
        var list = _controller.ActiveList;
        var current = _controller.CurrentSentence;
        _sentence.Inlines?.Clear();
        if (current is null)
        {
            _sentence.Inlines?.Add(new Run("Add a sentence in Settings."));
        }
        else
        {
            foreach (var part in SentenceHighlightProjection.Project(current, settings.ShowVocabularyCards))
                _sentence.Inlines?.Add(new Run(part.Text)
                {
                    Foreground = part.VocabularyId is null ? ParseColor(settings.TextColor, Brushes.White) : HighlightBrush(current, part.VocabularyId.Value),
                    TextDecorations = part.VocabularyId is null ? null : TextDecorations.Underline
                });
        }
        ToolTip.SetTip(_pen, settings.PenAction == FloatingPenAction.ListPractice
            ? "Practice this list: hear each sentence and type it" : "Writing practice: translate Vietnamese into English");
        _sentence.FontSize = settings.FontSize;
        _sentence.Foreground = ParseColor(settings.TextColor, Brushes.White);
        _sentence.IsHitTestVisible = settings.ShowVocabularyCards;
        _sentence.Cursor = settings.ShowVocabularyCards ? IbeamCursor : ArrowCursor;
        _progress.Text = $"{list.Name} · {(list.Sentences.Count == 0 ? 0 : list.CurrentSentenceIndex + 1)} / {list.Sentences.Count}";
        _previous.IsVisible = list.Sentences.Count > 1;
        _next.IsVisible = list.Sentences.Count > 1;
        _cardBackground.Background = new SolidColorBrush(Color.FromArgb(
            (byte)Math.Round(Math.Clamp(Math.Max(0.88, settings.BackgroundOpacity), 0, 1) * 255), 0x12, 0x17, 0x22));
        RenderVocabulary(current, settings.ShowVocabularyCards);
    }

    private async Task AddSelectedVocabularyAsync()
    {
        if (!_controller.Settings.ShowVocabularyCards || _controller.CurrentSentence is not { } current) return;
        var phrase = VocabularyRules.NormalizePhrase(_sentence.SelectedText);
        _sentence.SelectionStart = 0;
        _sentence.SelectionEnd = 0;
        if (string.IsNullOrWhiteSpace(phrase)) return;
        await _vocabulary.AddAsync(current, phrase);
    }

    private void RenderVocabulary(StudySentence? sentence, bool enabled)
    {
        _vocabularyCards.Children.Clear();
        // Keep the empty panel measured so the auto-sized window settles when cards are hidden.
        if (sentence?.Vocabulary.Any(v => v.Id == _highlightedItem && !v.IsHidden) != true) _highlightedItem = null;
        if (!enabled || sentence is null) return;
        foreach (var item in sentence.Vocabulary.Where(v => !v.IsHidden))
        {
            var accent = HighlightBrush(sentence, item.Id);
            var selected = item.Id == _highlightedItem;
            var row = new StackPanel { Spacing = 2 };
            var title = SettingsUi.Flow();
            title.Children.Add(new TextBlock { Text = item.Phrase, TextWrapping = TextWrapping.Wrap, FontWeight = FontWeight.Bold, FontSize = 14, Foreground = accent, VerticalAlignment = VerticalAlignment.Center });
            if (_audio is not null)
            {
                var vocabAudio = new Button { Content = "🔊", Classes = { "icon" }, Focusable = false };
                ToolTip.SetTip(vocabAudio, "Play the word");
                vocabAudio.Click += async (_, _) =>
                {
                    try
                    {
                        var st = _controller.Settings;
                        await _audio.ToggleAsync(item.Phrase, st.TtsVoice, st.TtsSpeed);
                    }
                    catch { /* playback errors are surfaced via AudioPlaybackState */ }
                };
                title.Children.Add(vocabAudio);
            }
            if (!string.IsNullOrWhiteSpace(item.PronunciationIpa))
                title.Children.Add(new TextBlock { Text = item.PronunciationIpa, FontSize = 12, FontStyle = FontStyle.Italic, Foreground = new SolidColorBrush(Color.Parse("#FF94A3B8")), VerticalAlignment = VerticalAlignment.Center });
            if (item.Status == VocabularyStatus.Pending)
                title.Children.Add(SettingsUi.Copy("Loading explanation…", 11, SettingsUi.Subtle));
            row.Children.Add(title);
            if (item.Status == VocabularyStatus.Failed)
                row.Children.Add(SettingsUi.Copy(item.LastError ?? "Explanation failed.", 12, SettingsUi.Error));
            if (item.Status == VocabularyStatus.Ready)
            {
                row.Children.Add(SettingsUi.Copy(item.Meaning, 13, new SolidColorBrush(Color.Parse("#FFF1F5F9"))));
                row.Children.Add(new TextBlock { Text = item.Example, TextWrapping = TextWrapping.Wrap, FontSize = 12,
                    FontStyle = FontStyle.Italic, Foreground = SettingsUi.Subtle });
            }
            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(8, 0, 0, 0) };
            if (item.Status == VocabularyStatus.Failed)
            {
                var retry = new Button { Content = "Retry", Classes = { "card" } };
                retry.Click += async (_, _) =>
                {
                    try { await _vocabulary.RetryAsync(sentence.Id, item.Id); }
                    catch { /* errors handled in workflow */ }
                };
                actions.Children.Add(retry);
            }
            var hide = new Button { Content = "Hide", Classes = { "card" } };
            hide.Click += (_, _) => _vocabulary.SetHidden(sentence.Id, item.Id, true);
            actions.Children.Add(hide);
            var delete = new Button { Content = "Delete", Classes = { "card" } };
            delete.Click += (_, _) => _vocabulary.Delete(sentence.Id, item.Id);
            actions.Children.Add(delete);
            var cardGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            cardGrid.Children.Add(row);
            Grid.SetColumn(actions, 1);
            cardGrid.Children.Add(actions);
            _vocabularyCards.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.Parse("#EB111C32")),
                BorderBrush = selected ? accent : new SolidColorBrush(accent.Color, 0x44 / 255.0),
                BorderThickness = new Thickness(selected ? 2 : 1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14, 10),
                Margin = new Thickness(0, 4),
                Child = cardGrid
            });
        }
    }


    private void SetNavVisible(bool visible)
    {
        var hasMultiple = _controller.ActiveList.Sentences.Count > 1;
        _previous.Opacity = visible && hasMultiple ? 1 : 0;
        _next.Opacity = visible && hasMultiple ? 1 : 0;
    }

    private void FocusVocabularyAtPointer(PointerReleasedEventArgs e)
    {
        if (!_controller.Settings.ShowVocabularyCards || _controller.CurrentSentence is not { } current) return;
        var pos = e.GetPosition(_sentence);
        var hit = _sentence.TextLayout.HitTestPoint(pos);
        if (!hit.IsInside) return;
        var offset = hit.CharacterHit.FirstCharacterIndex;
        foreach (var part in SentenceHighlightProjection.Project(current, true))
        {
            if (offset >= part.Text.Length) { offset -= part.Text.Length; continue; }
            if (part.VocabularyId is not Guid id) return;
            _highlightedItem = id;
            if (current.Vocabulary.Any(v => v.Id == id && v.IsHidden))
                _vocabulary.SetHidden(current.Id, id, false);
            else
                RenderVocabulary(current, true);
            return;
        }
    }

    private static readonly string[] HighlightPalette =
        ["#5EEAD4", "#FBBF24", "#38BDF8", "#F472B6", "#A78BFA", "#FB923C", "#4ADE80", "#E879F9"];

    private static SolidColorBrush HighlightBrush(StudySentence sentence, Guid vocabId)
    {
        for (var i = 0; i < sentence.Vocabulary.Count; i++)
        {
            if (sentence.Vocabulary[i].Id == vocabId)
                return new SolidColorBrush(Color.Parse(HighlightPalette[i % HighlightPalette.Length]));
        }
        return new SolidColorBrush(Color.Parse("#FF38BDF8"));
    }

    private static IBrush ParseColor(string value, IBrush fallback)
    {
        try { return new SolidColorBrush(Color.Parse(value)); }
        catch { return fallback; }
    }
}
