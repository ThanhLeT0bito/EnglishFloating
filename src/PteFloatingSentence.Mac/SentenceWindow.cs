using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows;

namespace PteFloatingSentence.Mac;

public sealed class SentenceWindow : Window
{
    private readonly MacAppController _controller;
    private readonly VocabularyWorkflow _vocabulary;
    private readonly SelectableTextBlock _sentence = new() { TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };
    private readonly TextBlock _progress = new() { FontSize = 12, Foreground = Brushes.LightGray, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly StackPanel _vocabularyCards = new() { Spacing = 5 };
    private readonly Button _previous = new() { Content = "‹", Width = 36 };
    private readonly Button _next = new() { Content = "›", Width = 36 };
    private readonly Border _surface;
    private readonly DispatcherTimer _positionSaveTimer;

    public SentenceWindow(MacAppController controller, VocabularyWorkflow vocabulary, Action openSettings)
    {
        _controller = controller;
        _vocabulary = vocabulary;
        Title = "EnglishFloating sentence";
        Topmost = true;
        ShowInTaskbar = false;
        CanResize = false;
        WindowDecorations = Avalonia.Controls.WindowDecorations.None;
        Width = 760;
        MinHeight = 75;
        MaxHeight = 600;
        SizeToContent = SizeToContent.Height;
        Background = Brushes.Transparent;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];

        var menu = new Button { Content = "⚙", Width = 36, Background = Brushes.Transparent, Foreground = Brushes.White };
        menu.Click += (_, _) => openSettings();
        _previous.Click += (_, _) => _controller.MoveCurrentSentence(-1);
        _next.Click += (_, _) => _controller.MoveCurrentSentence(1);
        foreach (var button in new[] { _previous, _next })
        {
            button.Background = Brushes.Transparent;
            button.Foreground = Brushes.White;
        }

        var centerContent = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
        centerContent.Children.Add(_sentence);
        centerContent.Children.Add(_progress);
        centerContent.Children.Add(new ScrollViewer
        {
            Content = _vocabularyCards,
            MaxHeight = 380,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled
        });
        var center = new ScrollViewer
        {
            Content = centerContent,
            MaxHeight = 520,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled
        };
        _sentence.PointerReleased += (_, _) => Dispatcher.UIThread.Post(async () => await AddSelectedVocabularyAsync());
        _sentence.DoubleTapped += (_, _) => Dispatcher.UIThread.Post(async () => await AddSelectedVocabularyAsync());
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto") };
        row.Children.Add(_previous);
        Grid.SetColumn(center, 1);
        row.Children.Add(center);
        Grid.SetColumn(_next, 2);
        row.Children.Add(_next);
        Grid.SetColumn(menu, 3);
        row.Children.Add(menu);

        _surface = new Border
        {
            CornerRadius = new CornerRadius(14),
            BorderBrush = new SolidColorBrush(Color.Parse("#88B8F7")),
            BorderThickness = new Thickness(1.5),
            Padding = new Thickness(10),
            Child = row
        };
        _progress.PointerPressed += (_, e) =>
        {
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
                    Foreground = part.VocabularyId is null ? ParseColor(settings.TextColor, Brushes.White) : Brushes.LightSkyBlue,
                    TextDecorations = part.VocabularyId is null ? null : TextDecorations.Underline
                });
        }
        _sentence.FontSize = settings.FontSize;
        _sentence.Foreground = ParseColor(settings.TextColor, Brushes.White);
        _sentence.IsHitTestVisible = settings.ShowVocabularyCards;
        _sentence.Cursor = settings.ShowVocabularyCards ? new Cursor(StandardCursorType.Ibeam) : new Cursor(StandardCursorType.Arrow);
        _progress.Text = $"{list.Name} · {(list.Sentences.Count == 0 ? 0 : list.CurrentSentenceIndex + 1)} / {list.Sentences.Count}";
        _previous.IsEnabled = list.Sentences.Count > 1;
        _next.IsEnabled = list.Sentences.Count > 1;
        _surface.Background = new SolidColorBrush(Color.FromArgb(
            (byte)Math.Round(Math.Clamp(settings.BackgroundOpacity, 0, 1) * 255), 10, 17, 33));
        RenderVocabulary(current, settings.ShowVocabularyCards);
    }

    private async Task AddSelectedVocabularyAsync()
    {
        if (!_controller.Settings.ShowVocabularyCards || _controller.CurrentSentence is not { } current) return;
        var phrase = VocabularyRules.NormalizePhrase(_sentence.SelectedText);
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
            var row = new StackPanel { Spacing = 2 };
            row.Children.Add(new TextBlock { Text = $"{item.Phrase}  {item.PronunciationIpa}", FontWeight = FontWeight.SemiBold, Foreground = Brushes.LightSkyBlue });
            row.Children.Add(new TextBlock { Text = item.Status switch
            {
                VocabularyStatus.Ready => item.Meaning,
                VocabularyStatus.Failed => item.LastError ?? "Explanation failed.",
                _ => "Loading explanation…"
            }, TextWrapping = TextWrapping.Wrap, Foreground = Brushes.White });
            if (item.Status == VocabularyStatus.Ready)
                row.Children.Add(new TextBlock { Text = item.Example, TextWrapping = TextWrapping.Wrap, Foreground = Brushes.LightGray });
            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5 };
            if (item.Status == VocabularyStatus.Failed)
            {
                var retry = new Button { Content = "Retry" };
                retry.Click += async (_, _) => await _vocabulary.RetryAsync(sentence.Id, item.Id);
                actions.Children.Add(retry);
            }
            var hide = new Button { Content = "Hide" };
            hide.Click += (_, _) => _vocabulary.SetHidden(sentence.Id, item.Id, true);
            actions.Children.Add(hide);
            var delete = new Button { Content = "Delete" };
            delete.Click += (_, _) => _vocabulary.Delete(sentence.Id, item.Id);
            actions.Children.Add(delete);
            row.Children.Add(actions);
            _vocabularyCards.Children.Add(new Border
            {
                BorderBrush = Brushes.SteelBlue,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(7),
                Child = row
            });
        }
    }

    private static IBrush ParseColor(string value, IBrush fallback)
    {
        try { return new SolidColorBrush(Color.Parse(value)); }
        catch { return fallback; }
    }
}
