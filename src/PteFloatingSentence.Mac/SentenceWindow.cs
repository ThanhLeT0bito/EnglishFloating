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
    private readonly MacAppController _controller;
    private readonly VocabularyWorkflow _vocabulary;
    private readonly SelectableTextBlock _sentence = new() { TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };
    private readonly TextBlock _progress = new() { FontSize = 12, Foreground = Brushes.LightGray, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly StackPanel _vocabularyCards = new() { Spacing = 5 };
    private readonly Button _previous = new() { Content = "‹" };
    private readonly Button _next = new() { Content = "›" };
    private readonly ISentenceAudioPlayback? _audio;
    private readonly Button _audioButton = new() { Content = "🔊", Classes = { "icon" }, Margin = new Thickness(4, 0, 0, 0) };
    private readonly Border _surface;
    private readonly Border _cardBackground;
    private readonly DispatcherTimer _positionSaveTimer;

    public SentenceWindow(MacAppController controller, VocabularyWorkflow vocabulary, Action openSettings,
        ISentenceAudioPlayback? audio = null, Action? startPractice = null, Action? quit = null)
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
        if (_audio is not null)
        {
            ToolTip.SetTip(_audioButton, "Play audio (TTS)");
            _audioButton.Click += async (_, _) =>
            {
                if (_controller.CurrentSentence is not { } sentence) return;
                var settings = _controller.Settings;
                await _audio.ToggleAsync(SentencePhrasing.GetDisplayText(sentence.Text, sentence.PhraseBreakAfterWordIndices), settings.TtsVoice, settings.TtsSpeed);
            };
            _audio.StateChanged += state => Dispatcher.UIThread.Post(() =>
            {
                _audioButton.Content = state.IsLoading ? "…" : state.IsPlaying ? "⏹" : "🔊";
                if (state.Error is not null) ToolTip.SetTip(_audioButton, state.Error);
            });
            progressRow.Children.Add(_audioButton);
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
            if (!string.IsNullOrWhiteSpace(_sentence.SelectedText))
                await AddSelectedVocabularyAsync();
            else
                UnhideWordAtPointer(e);
        }, DispatcherPriority.Background);
        _sentence.DoubleTapped += (_, _) => Dispatcher.UIThread.Post(async () => await AddSelectedVocabularyAsync(), DispatcherPriority.Background);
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
        var contextMenu = new ContextMenu();
        if (startPractice is not null)
        {
            var practice = new MenuItem { Header = "Start Practice" };
            practice.Click += (_, _) => startPractice();
            contextMenu.Items.Add(practice);
        }
        var settingsItem = new MenuItem { Header = "Settings" };
        settingsItem.Click += (_, _) => openSettings();
        contextMenu.Items.Add(settingsItem);
        if (quit is not null)
        {
            var exit = new MenuItem { Header = "Exit" };
            exit.Click += (_, _) => quit();
            contextMenu.Items.Add(exit);
        }
        _surface.ContextMenu = contextMenu;
        // Drag the window from anywhere on the card except the selectable sentence text.
        card.PointerPressed += (_, e) =>
        {
            if (e.Source is Visual source && source.FindAncestorOfType<SelectableTextBlock>(true) is not null) return;
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
                BeginMoveDrag(e);
        };
        Content = _surface;
        _controller.Changed += (_, _) => Render();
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
        _sentence.FontSize = settings.FontSize;
        _sentence.Foreground = ParseColor(settings.TextColor, Brushes.White);
        _sentence.IsHitTestVisible = settings.ShowVocabularyCards;
        _sentence.Cursor = settings.ShowVocabularyCards ? new Cursor(StandardCursorType.Ibeam) : new Cursor(StandardCursorType.Arrow);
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
        _vocabularyCards.IsVisible = enabled;
        if (!enabled || sentence is null) return;
        foreach (var item in sentence.Vocabulary.Where(v => !v.IsHidden))
        {
            var accent = HighlightBrush(sentence, item.Id);
            var row = new StackPanel { Spacing = 2 };
            var title = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            title.Children.Add(new TextBlock { Text = item.Phrase, FontWeight = FontWeight.Bold, FontSize = 14, Foreground = accent, VerticalAlignment = VerticalAlignment.Center });
            if (_audio is not null)
            {
                var vocabAudio = new Button { Content = "🔊", Classes = { "icon" } };
                ToolTip.SetTip(vocabAudio, "Play the word");
                vocabAudio.Click += async (_, _) =>
                {
                    var st = _controller.Settings;
                    await _audio.ToggleAsync(item.Phrase, st.TtsVoice, st.TtsSpeed);
                };
                title.Children.Add(vocabAudio);
            }
            if (!string.IsNullOrWhiteSpace(item.PronunciationIpa))
                title.Children.Add(new TextBlock { Text = item.PronunciationIpa, FontSize = 12, FontStyle = FontStyle.Italic, Foreground = new SolidColorBrush(Color.Parse("#FF94A3B8")), VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(title);
            row.Children.Add(new TextBlock { Text = item.Status switch
            {
                VocabularyStatus.Ready => item.Meaning,
                VocabularyStatus.Failed => item.LastError ?? "Explanation failed.",
                _ => "Loading explanation…"
            }, TextWrapping = TextWrapping.Wrap, FontSize = 13,
                Foreground = item.Status == VocabularyStatus.Failed ? new SolidColorBrush(Color.Parse("#FFFCA5A5")) : new SolidColorBrush(Color.Parse("#FFF1F5F9")) });
            if (item.Status == VocabularyStatus.Ready)
                row.Children.Add(new TextBlock { Text = item.Example, TextWrapping = TextWrapping.Wrap, FontSize = 12, FontStyle = FontStyle.Italic, Foreground = new SolidColorBrush(Color.Parse("#FF94A3B8")) });
            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(8, 0, 0, 0) };
            if (item.Status == VocabularyStatus.Failed)
            {
                var retry = new Button { Content = "Retry", Classes = { "card" } };
                retry.Click += async (_, _) => await _vocabulary.RetryAsync(sentence.Id, item.Id);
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
                BorderBrush = accent,
                BorderThickness = new Thickness(1),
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

    private void UnhideWordAtPointer(PointerReleasedEventArgs e)
    {
        if (!_controller.Settings.ShowVocabularyCards || _controller.CurrentSentence is not { } current) return;
        var pos = e.GetPosition(_sentence);
        var hit = _sentence.TextLayout.HitTestPoint(pos);
        var text = string.Concat(_sentence.Inlines?.OfType<Run>().Select(r => r.Text) ?? []);
        if (hit.TextPosition < 0 || hit.TextPosition >= text.Length) return;
        var start = hit.TextPosition;
        while (start > 0 && char.IsLetterOrDigit(text[start - 1])) start--;
        var end = hit.TextPosition;
        while (end < text.Length && char.IsLetterOrDigit(text[end])) end++;
        if (end <= start) return;
        var word = text[start..end];
        var match = VocabularyRules.FindEquivalent(current.Vocabulary, word);
        if (match is { IsHidden: true })
            _vocabulary.SetHidden(current.Id, match.Id, false);
    }

    private static readonly string[] HighlightPalette = ["#FF38BDF8", "#FF34D399", "#FFFBBF24", "#FFA78BFA", "#FFF472B6"];

    private static IBrush HighlightBrush(StudySentence sentence, Guid vocabId)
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
