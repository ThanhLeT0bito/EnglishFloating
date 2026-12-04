using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PteFloatingSentence.Core;

namespace PteFloatingSentence.Mac;

public sealed class FloatingFlashcardSession
{
    private readonly MacAppController _controller;
    private IReadOnlyList<FlashcardItem> _cards = [];
    private string? _deckKey;
    public FloatingFlashcardSession(MacAppController controller) { _controller = controller; Refresh(); }
    public int CurrentIndex { get; private set; }
    public int CardCount => _cards.Count;
    public bool IsShowingBack { get; private set; }
    public int CycleCount { get; private set; }
    public string DeckName { get; private set; } = string.Empty;
    public FlashcardItem? CurrentCard => CurrentIndex < _cards.Count ? _cards[CurrentIndex] : null;

    public void Refresh()
    {
        var oldKey = CurrentCard?.CardKey;
        var summaries = FlashcardDeckProjection.GetDeckSummaries(_controller.Settings);
        var deck = summaries.FirstOrDefault(item => item.DeckKey == _controller.Settings.ActiveFlashcardDeckKey)
            ?? summaries.FirstOrDefault(item => item.ReadyCount > 0) ?? summaries.FirstOrDefault();
        var changedDeck = _deckKey != deck?.DeckKey;
        _deckKey = deck?.DeckKey;
        DeckName = deck?.Name ?? "Flashcards";
        _cards = deck is null ? [] : FlashcardDeckProjection.GetDeckCards(_controller.Settings, deck.DeckKey, onlyActive: true);
        var oldIndex = _cards.ToList().FindIndex(card => card.CardKey == oldKey);
        CurrentIndex = oldIndex >= 0 ? oldIndex : Math.Clamp(CurrentIndex, 0, Math.Max(0, _cards.Count - 1));
        if (changedDeck || CurrentCard?.CardKey != oldKey) IsShowingBack = false;
        if (changedDeck) { CurrentIndex = 0; CycleCount = 0; }
    }

    public void Flip() { if (CurrentCard is not null) IsShowingBack = !IsShowingBack; }
    public void Move(int direction)
    {
        if (_cards.Count == 0) return;
        CurrentIndex = (CurrentIndex + direction % _cards.Count + _cards.Count) % _cards.Count;
        IsShowingBack = false;
    }
    public void Rate(FlashcardRating rating)
    {
        if (!IsShowingBack || CurrentCard is not { } card) return;
        if (CurrentIndex == _cards.Count - 1) CycleCount++;
        Move(1);
        _controller.Update(FlashcardRules.ApplyRating(_controller.Settings, card.CardKey, rating, DateTimeOffset.UtcNow));
        Refresh();
    }
    public void MarkDone()
    {
        if (CurrentCard is not { } card) return;
        Move(1);
        _controller.Update(FlashcardRules.SetMarkedDone(_controller.Settings, card.CardKey, true, DateTimeOffset.UtcNow));
        Refresh();
    }
}

public sealed class FlashcardWindow : Window
{
    private readonly MacAppController _controller;
    private readonly FloatingFlashcardSession _session;
    private readonly TextBlock _deck = new() { FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _phrase = new() { FontSize = 27, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };
    private readonly TextBlock _ipa = new() { Foreground = Brushes.LightGray, TextAlignment = TextAlignment.Center };
    private readonly TextBlock _meaning = new() { TextWrapping = TextWrapping.Wrap, FontSize = 16 };
    private readonly TextBlock _example = new() { TextWrapping = TextWrapping.Wrap, Foreground = Brushes.LightGray, FontStyle = FontStyle.Italic };
    private readonly TextBlock _source = new() { TextWrapping = TextWrapping.Wrap, FontSize = 12, Foreground = Brushes.LightGray };
    private readonly TextBlock _progress = new() { HorizontalAlignment = HorizontalAlignment.Center, Foreground = Brushes.LightGray };
    private readonly StackPanel _back = new() { Spacing = 12 };
    private readonly Button _again;
    private readonly Button _hard;
    private readonly Button _remembered;
    private readonly Button _done;

    public FlashcardWindow(MacAppController controller, Action openSettings)
    {
        _controller = controller;
        _session = new(controller);
        Title = "EnglishFloating flashcards";
        Width = 430;
        Height = 420;
        MinWidth = 350;
        MinHeight = 300;
        Topmost = true;
        ShowInTaskbar = false;
        WindowDecorations = WindowDecorations.None;
        Background = Brushes.Transparent;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        MacWindowSpaces.Attach(this);

        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto,Auto"), RowSpacing = 12 };
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), ColumnSpacing = 8 };
        _deck.PointerPressed += (_, args) => { if (args.GetCurrentPoint(this).Properties.IsLeftButtonPressed) BeginMoveDrag(args); };
        header.Children.Add(_deck);
        var settings = Button("Settings", openSettings); Grid.SetColumn(settings, 1); header.Children.Add(settings);
        var hide = Button("Hide", HideOverlay); Grid.SetColumn(hide, 2); header.Children.Add(hide);
        root.Children.Add(header);

        _back.Children.Add(_meaning); _back.Children.Add(_example); _back.Children.Add(_source);
        var face = new StackPanel { Spacing = 12, VerticalAlignment = VerticalAlignment.Center };
        face.Children.Add(_phrase); face.Children.Add(_ipa); face.Children.Add(_back);
        // A real button handles both mouse/touch clicks; dragging is limited to the header.
        var flip = Button(string.Empty, () => { _session.Flip(); Render(); });
        flip.Content = new ScrollViewer { Content = face, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
        flip.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        flip.VerticalContentAlignment = VerticalAlignment.Center;
        flip.Background = Brushes.Transparent;
        Grid.SetRow(flip, 1); root.Children.Add(flip);

        var ratings = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Spacing = 7 };
        _again = Button("Again", () => Rate(FlashcardRating.Again));
        _hard = Button("Hard", () => Rate(FlashcardRating.Hard));
        _remembered = Button("Remembered", () => Rate(FlashcardRating.Remembered));
        _done = Button("Done", () => { _session.MarkDone(); Render(); });
        ratings.Children.Add(_again); ratings.Children.Add(_hard); ratings.Children.Add(_remembered); ratings.Children.Add(_done);
        Grid.SetRow(ratings, 2); root.Children.Add(ratings);
        var navigation = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 12 };
        navigation.Children.Add(Button("‹", () => Move(-1)));
        Grid.SetColumn(_progress, 1); navigation.Children.Add(_progress);
        var next = Button("›", () => Move(1)); Grid.SetColumn(next, 2); navigation.Children.Add(next);
        Grid.SetRow(navigation, 3); root.Children.Add(navigation);

        Content = new Border { Background = new SolidColorBrush(Color.Parse("#EE111827")), BorderBrush = new SolidColorBrush(Color.Parse("#5EEAD4")), BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(14), Padding = new Thickness(16), Child = root };
        _controller.Changed += ControllerChanged;
        Closed += (_, _) => _controller.Changed -= ControllerChanged;
        KeyDown += (_, args) =>
        {
            switch (args.Key)
            {
                case Key.Space: _session.Flip(); Render(); break;
                case Key.Left: Move(-1); break;
                case Key.Right: Move(1); break;
                case Key.D1: Rate(FlashcardRating.Again); break;
                case Key.D2: Rate(FlashcardRating.Hard); break;
                case Key.D3: Rate(FlashcardRating.Remembered); break;
                case Key.D: _session.MarkDone(); Render(); break;
                case Key.Escape: HideOverlay(); break;
                default: return;
            }
            args.Handled = true;
        };
        Render();
    }

    private static Button Button(string label, Action action)
    {
        var button = new Button { Content = label, Padding = new Thickness(9, 7), Foreground = Brushes.White };
        button.Click += (_, _) => action();
        return button;
    }
    private void ControllerChanged(object? sender, EventArgs args) => Refresh();
    public void Refresh() { _session.Refresh(); Render(); }
    private void Move(int direction) { _session.Move(direction); Render(); }
    private void Rate(FlashcardRating rating) { _session.Rate(rating); Render(); }
    private void HideOverlay() => _controller.Update(_controller.Settings with { ShowFloatingFlashcard = false });
    private void Render()
    {
        var card = _session.CurrentCard;
        _deck.Text = _session.DeckName;
        _phrase.Text = card?.Phrase ?? "No active cards in this deck";
        _ipa.Text = card?.PronunciationIpa ?? string.Empty;
        _meaning.Text = card?.Meaning ?? string.Empty;
        _example.Text = card?.Example ?? string.Empty;
        _source.Text = card?.SourceSentences.FirstOrDefault()?.Text is { } source ? $"Source: {source}" : string.Empty;
        _back.IsVisible = _session.IsShowingBack && card is not null;
        _again.IsEnabled = _hard.IsEnabled = _remembered.IsEnabled = _back.IsVisible;
        _done.IsEnabled = card is not null;
        _progress.Text = card is null ? "0 / 0 · Open Settings to choose a deck" : $"{_session.CurrentIndex + 1} / {_session.CardCount} · {card.State} · Cycle {_session.CycleCount + 1}";
    }
}
