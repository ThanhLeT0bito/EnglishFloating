using PteFloatingSentence.Windows.Infrastructure;
using static PteFloatingSentence.Mac.FlashcardUi;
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
    private readonly CardReviewQueue? _review;
    public string Feedback { get; private set; } = "";
    public FloatingFlashcardSession(MacAppController controller, CardReviewQueue? review = null)
    {
        _controller = controller;
        _review = review;
        Refresh();
    }
    public int CurrentIndex { get; private set; }
    public int CardCount => _cards.Count;
    public bool IsShowingBack { get; private set; }
    public int CycleCount { get; private set; }
    public string DeckName { get; private set; } = string.Empty;
    public FlashcardItem? CurrentCard => CurrentIndex < _cards.Count ? _cards[CurrentIndex] : null;

    public void Refresh()
    {
        var oldKey = _review?.Keys.FirstOrDefault() ?? CurrentCard?.CardKey;
        var summaries = FlashcardDeckProjection.GetDeckSummaries(_controller.Settings);
        var deck = summaries.FirstOrDefault(item => item.DeckKey == _controller.Settings.ActiveFlashcardDeckKey)
            ?? summaries.FirstOrDefault(item => item.ReadyCount > 0) ?? summaries.FirstOrDefault();
        var changedDeck = _deckKey != deck?.DeckKey;
        _deckKey = deck?.DeckKey;
        DeckName = deck?.Name ?? "Flashcards";
        _cards = deck is null ? [] : FlashcardDeckProjection.GetDeckCards(_controller.Settings, deck.DeckKey, onlyActive: true);
        if (_review != null) _cards = _review.Remaining(_cards);
        var oldIndex = _cards.ToList().FindIndex(card => card.CardKey == oldKey);
        CurrentIndex = oldIndex >= 0 ? oldIndex : Math.Clamp(CurrentIndex, 0, Math.Max(0, _cards.Count - 1));
        if (changedDeck || CurrentCard?.CardKey != oldKey) IsShowingBack = false;
        if (changedDeck) { Feedback = ""; CurrentIndex = 0; CycleCount = 0; }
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
        var updated = FlashcardRules.ApplyRating(_controller.Settings, card.CardKey, rating, DateTimeOffset.Now);
        Feedback = DueCards.NextReview(updated, card);
        if (_review is null)
        {
            if (CurrentIndex == _cards.Count - 1) CycleCount++;
            Move(1);
        }
        else
        {
            _review.Complete(card.CardKey, rating);
            CurrentIndex = 0;
            IsShowingBack = false;
        }
        _controller.Update(updated);
        Refresh();
    }
    public void MarkDone()
    {
        if (CurrentCard is not { } card) return;
        _review?.Complete(card.CardKey, null);
        Move(1);
        _controller.Update(FlashcardRules.SetMarkedDone(_controller.Settings, card.CardKey, true, DateTimeOffset.UtcNow));
        Refresh();
    }
}

internal static class FlashcardUi
{
    internal const string Muted = "#94A3B8", Slate = "#263449", Blue = "#2563EB", Green = "#16A34A", Red = "#DC2626";
    internal static IBrush Ink(string hex) => Brush.Parse(hex);
    internal static TextBlock Label(string? text, double size = 12, string color = "#F8FAFC", bool bold = false) =>
        new() { Text = text, FontSize = size, Foreground = Ink(color), FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal,
            VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
    internal static Border Box(Control child, double padding = 12, string background = "#111827", string edge = "#334155") =>
        new() { Child = child, Background = Ink(background), BorderBrush = Ink(edge), BorderThickness = new(1),
            CornerRadius = new(8), Padding = new(padding) };
    internal static Border TagLabel(string text, string color = "#38BDF8")
    {
        var tag = Box(Label(text, 11, color, true), 0, "#1B3449", "Transparent");
        tag.Padding = new(5, 2);
        tag.CornerRadius = new(4);
        tag.VerticalAlignment = VerticalAlignment.Center;
        return tag;
    }
    internal static Button Btn(string title, Action run, string color = Slate, bool enabled = true)
    {
        var b = new Button { Content = title, FontSize = 12, Padding = new(10, 7), MinHeight = 0, MinWidth = 0,
            VerticalAlignment = VerticalAlignment.Center, Background = Ink(color), Foreground = Brushes.White, IsEnabled = enabled };
        b.Click += (_, _) => run();
        return b;
    }
    internal static StackPanel Line(params Control[] elements)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7, VerticalAlignment = VerticalAlignment.Center };
        foreach (var element in elements) row.Children.Add(element);
        return row;
    }
    internal static Grid Layout(string columns, string rows, double gap, params Control[] elements)
    {
        var grid = new Grid { ColumnDefinitions = new(columns), RowDefinitions = new(rows), RowSpacing = gap, ColumnSpacing = gap };
        for (int i = 0; i < elements.Length; i++)
        {
            Grid.SetColumn(elements[i], i % grid.ColumnDefinitions.Count);
            Grid.SetRow(elements[i], i / grid.ColumnDefinitions.Count);
            grid.Children.Add(elements[i]);
        }
        return grid;
    }
    internal static string Meaning(AppSettings settings, FlashcardItem card) =>
        VocabularyCheckRules.MeaningIn(settings, card, settings.FlashcardMeaningLanguage) ?? card.Meaning;

    internal static Button Face(FloatingFlashcardSession session, AppSettings settings, bool small, Action flip)
    {
        var card = session.CurrentCard;
        var back = session.IsShowingBack && card != null;
        var stack = new StackPanel { Spacing = small ? 7 : 10, VerticalAlignment = VerticalAlignment.Center };
        void Add(string? text, int size, string color, bool bold = false, bool italic = false)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            var line = Label(text, size, color, bold);
            if (!back) line.TextAlignment = TextAlignment.Center;
            if (italic) line.FontStyle = FontStyle.Italic;
            stack.Children.Add(line);
        }
        if (small && !back) Add(session.Feedback, 11, "#34D399");
        Add(card?.Phrase ?? "No ready cards in deck", back ? (small ? 15 : 18) : (small ? 20 : 24), "#F8FAFC", true);
        Add(card?.PronunciationIpa, small ? 12 : 15, Muted);
        if (back && card != null)
        {
            Add(Meaning(settings, card), small ? 14 : 16, "#60A5FA", true);
            Add(card.Example, small ? 12 : 14, "#E2E8F0", italic: true);
            foreach (var source in card.SourceSentences) Add("Source: " + source.Text, 11, Muted);
        }
        else Add(small ? "Click or Space to flip" : "Click or press Space to flip", small ? 10 : 12, "#71839C");

        var button = Btn("", flip, small ? "#151F32" : "#161F30");
        button.Name = "FlipCard";
        button.Classes.Add("card");
        button.Content = new ScrollViewer { Content = stack };
        button.Padding = new(small ? 10 : 22);
        button.BorderBrush = Ink("#334155");
        button.BorderThickness = new(1);
        button.CornerRadius = new(8);
        button.HorizontalAlignment = HorizontalAlignment.Stretch;
        button.VerticalAlignment = VerticalAlignment.Stretch;
        button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        button.VerticalContentAlignment = VerticalAlignment.Center;
        return button;
    }

    internal static Grid Navigation(FloatingFlashcardSession session, bool small, Action refresh)
    {
        Button Rate(string name, FlashcardRating rating, string color)
        {
            var button = Btn(name, () => { session.Rate(rating); refresh(); }, color, session.IsShowingBack);
            button.Classes.Add("flashRating");
            return button;
        }
        var ratings = Line(Rate("Again", FlashcardRating.Again, Red), Rate("Hard", FlashcardRating.Hard, "#D97706"),
            Rate("Remembered", FlashcardRating.Remembered, Green));
        ratings.HorizontalAlignment = HorizontalAlignment.Center;
        ratings.Spacing = small ? 4 : 8;
        Button Move(string text, int offset) => Btn(text, () => { session.Move(offset); refresh(); },
            small ? "Transparent" : Slate, session.CardCount > 0);
        var prev = Move(small ? "" : "◀ Prev", -1);
        var next = Move(small ? "" : "Next ▶", 1);
        next.HorizontalAlignment = HorizontalAlignment.Right;
        if (small)
        {
            void ConfigureArrow(Button button, string name, string geometry)
            {
                button.Name = name;
                button.Content = new PathIcon { Data = Geometry.Parse(geometry), Width = 12, Height = 20 };
                button.Width = 40;
                button.Height = 34;
                button.Padding = new(0);
                button.Background = Ink("#263449");
                button.HorizontalContentAlignment = HorizontalAlignment.Center;
                button.VerticalContentAlignment = VerticalAlignment.Center;
                Avalonia.Automation.AutomationProperties.SetName(button, name);
                ToolTip.SetTip(button, name);
            }
            ConfigureArrow(prev, "Previous", "M10,0 L12,2 L4,10 L12,18 L10,20 L0,10 Z");
            ConfigureArrow(next, "Next", "M2,0 L0,2 L8,10 L0,18 L2,20 L12,10 Z");
            foreach (var b in ratings.Children.OfType<Button>()) b.Padding = new(8, 5);
        }
        return Layout("*,Auto,*", "Auto", 4, prev, ratings, next);
    }

    internal static Task PlayCard(FlashcardItem card, AppSettings settings, ISentenceAudioPlayback? audio) =>
        audio?.ToggleAsync(card.Phrase, settings.TtsVoice, settings.TtsSpeed) ?? Task.CompletedTask;

    internal static bool StudyKey(Key key, FloatingFlashcardSession session)
    {
        switch (key)
        {
            case Key.Space: session.Flip(); break;
            case Key.Left: session.Move(-1); break;
            case Key.Right: session.Move(1); break;
            case Key.D1 or Key.NumPad1: session.Rate(FlashcardRating.Again); break;
            case Key.D2 or Key.NumPad2: session.Rate(FlashcardRating.Hard); break;
            case Key.D3 or Key.NumPad3: session.Rate(FlashcardRating.Remembered); break;
            case Key.D: session.MarkDone(); break;
            default: return false;
        }
        return true;
    }
}

public sealed class FlashcardWindow : Window
{
    private readonly MacAppController _controller;
    private readonly FloatingFlashcardSession _session;
    private readonly Action _openSettings;
    private readonly ISentenceAudioPlayback? _audio;

    public FlashcardWindow(MacAppController controller, Action openSettings, ISentenceAudioPlayback? audio = null)
    {
        _controller = controller;
        _session = new(controller);
        _openSettings = openSettings;
        _audio = audio;
        Title = "EnglishFloating flashcards";
        Width = 380;
        Height = 250;
        MinWidth = 320;
        MinHeight = 220;
        Topmost = true;
        ShowInTaskbar = false;
        WindowDecorations = WindowDecorations.None;
        Background = Brushes.Transparent;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        MacWindowSpaces.Attach(this);
        _controller.Changed += ControllerChanged;
        Closing += (_, e) =>
        {
            if (e.CloseReason != WindowCloseReason.WindowClosing) return;
            e.Cancel = true;
            HideOverlay();
        };
        Closed += (_, _) => _controller.Changed -= ControllerChanged;
        // The newly focused card button would otherwise flip again on Space release.
        AddHandler(KeyUpEvent, (_, e) =>
        {
            if (e.Key == Key.Space) e.Handled = true;
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key == Key.Escape) HideOverlay();
            else if (e.KeyModifiers != KeyModifiers.None) return;
            else if (e.Key == Key.A && _session.CurrentCard is { } card)
                PlayCardSafe(card, _controller.Settings);
            else if (StudyKey(e.Key, _session)) Render();
            else return;
            e.Handled = true;
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        Render();
    }

    private async void PlayCardSafe(FlashcardItem card, AppSettings settings)
    {
        try { await PlayCard(card, settings, _audio); }
        catch { /* playback errors are surfaced via AudioPlaybackState */ }
    }

    private void ControllerChanged(object? sender, EventArgs args) => Refresh();
    public void Refresh() { _session.Refresh(); Render(); }
    private void HideOverlay() => _controller.Update(_controller.Settings with { ShowFloatingFlashcard = false });
    private void Render()
    {
        var card = _session.CurrentCard;
        var settings = _controller.Settings;
        var deck = Label(_session.DeckName, 11, "#E2E8F0", true);
        deck.TextWrapping = TextWrapping.NoWrap;
        deck.TextTrimming = TextTrimming.CharacterEllipsis;
        var badge = Box(deck, 3, "#1E293B", "Transparent");
        badge.VerticalAlignment = VerticalAlignment.Center;
        badge.HorizontalAlignment = HorizontalAlignment.Left;
        var progress = $"{(card == null ? 0 : _session.CurrentIndex + 1)} / {_session.CardCount}";
        if (_session.CycleCount > 0) progress += $" · ↻{_session.CycleCount}";
        var status = TagLabel(card?.State.ToString() ?? "");
        status.IsVisible = card != null;
        var info = Layout("*,Auto,Auto", "Auto", 5, badge, status, Label(progress, 11, Muted));
        info.HorizontalAlignment = HorizontalAlignment.Left;
        var listen = Btn("🔊", async () =>
        {
            try
            {
                if (card != null) await PlayCard(card, settings, _audio);
            }
            catch { /* playback errors are surfaced via AudioPlaybackState */ }
        }, "Transparent", card != null);
        ToolTip.SetTip(listen, "Listen (A)");
        var actions = Line(listen, Btn("✓ Done", _session.MarkDone, "#1E293B", card != null),
            Btn("⚙", _openSettings, "Transparent"), Btn("✕", HideOverlay, "Transparent"));
        actions.Spacing = 3;
        foreach (var b in actions.Children.OfType<Button>()) b.Padding = new(4, 3);
        var header = Layout("*,Auto", "Auto", 5, info, actions);
        header.Background = Brushes.Transparent;
        header.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) BeginMoveDrag(e);
        };
        var face = Face(_session, settings, true, () => { _session.Flip(); Render(); });
        var root = Box(Layout("*", "Auto,*,Auto", 8, header, face, Navigation(_session, true, Render)), 12, "#FA0F172A");
        root.CornerRadius = new(12);
        Content = root;
    }
}
