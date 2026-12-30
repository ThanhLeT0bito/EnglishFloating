using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Mac;

public sealed class PracticeSettingsPage : UserControl
{
    private static readonly IBrush Muted = Brush.Parse("#94A3B8");
    private static readonly IBrush Accent = Brush.Parse("#38BDF8");
    private static readonly IBrush Correct = Brush.Parse("#34D399");
    private readonly MacAppController _controller;
    private readonly ISentenceAudioPlayback? _audio;
    private readonly ComboBox _lists = new() { Name = "StudyListSelector", Width = 200 };
    private readonly ComboBox _modes = new() { Name = "PracticeModeSelector", Width = 170, ItemsSource = new[] { "Text hints", "Listen & write" } };
    private readonly TextBlock _progress = new() { Name = "PracticeProgress", Foreground = Accent, FontSize = 13, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _play = new() { Content = "🔊", Focusable = false, Classes = { "icon" } };
    private readonly TextBlock _empty = new() { Text = "No sentences available in this list to practice.", Foreground = Muted, FontSize = 13, Margin = new Thickness(0, 16, 0, 0) };
    private readonly StackPanel _exercise = new() { Spacing = 14 };
    private readonly WrapPanel _words = new() { ItemSpacing = 8, LineSpacing = 6 };
    private readonly TextBlock _error = new() { FontSize = 13, Foreground = Brush.Parse("#FCA5A5"), FontWeight = FontWeight.SemiBold };
    private readonly TextBlock _answer = new() { Name = "RevealedAnswer", FontSize = 13, Foreground = Accent };
    private readonly TextBlock _status = new() { Foreground = Muted, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
    private readonly Border _completion = new() { Name = "CompletionPanel", CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 12),
        Background = Brush.Parse("#26059669"), BorderBrush = Brush.Parse("#10B981"), BorderThickness = new Thickness(1) };
    private readonly TextBlock _completed = new() { Foreground = Correct, FontWeight = FontWeight.Bold, FontSize = 13 };
    private readonly TextBlock _detail = new() { Foreground = Brush.Parse("#D1FAE5"), FontSize = 12, TextWrapping = TextWrapping.Wrap };
    private readonly HashSet<int> _skipped = [];
    private readonly Dictionary<(Guid list, Guid sentence), bool> _changes = [];
    private ReviewPracticeSession _session = null!;
    private PracticeMode? _mode;
    private TextBox? _input;
    private bool _loading;
    private bool _playing;

    public PracticeSettingsPage(MacAppController controller, ISentenceAudioPlayback? audio)
    {
        _controller = controller;
        _audio = audio;
        _lists.SelectionChanged += (_, _) =>
        {
            if (!_loading && _lists.SelectedItem is ComboBoxItem { Tag: Guid id }) Load(ListById(id));
        };
        _modes.SelectionChanged += (_, _) =>
        {
            if (_loading) return;
            _mode = _modes.SelectedIndex == 1 ? PracticeMode.ListenAndWrite : PracticeMode.TextHints;
            _session.SetMode(_mode.Value);
            Render();
        };
        _play.Click += async (_, _) =>
        {
            if (_audio is null) return;
            _input?.Focus();
            var settings = _controller.Settings;
            _playing = true;
            try
            {
                await _audio.ToggleAsync(_session.CurrentReview.OriginalText, settings.TtsVoice, settings.TtsSpeed);
            }
            catch
            {
                _playing = false;
            }
        };
        ToolTip.SetTip(_play, "Play audio (TTS)");
        void OnControllerChanged(object? _, EventArgs __) => Sync();
        AttachedToVisualTree += (_, _) =>
        {
            if (_audio != null) _audio.StateChanged += OnAudio;
            _controller.Changed += OnControllerChanged;
            Sync();
            Dispatcher.UIThread.Post(() => { if (IsEffectivelyVisible) _input?.Focus(); }, DispatcherPriority.Loaded);
        };
        DetachedFromVisualTree += (_, _) =>
        {
            if (_audio != null) _audio.StateChanged -= OnAudio;
            _controller.Changed -= OnControllerChanged;
            StopAudio();
        };

        var selectors = new WrapPanel { ItemSpacing = 16, LineSpacing = 10 };
        selectors.Children.Add(Row(Label("Study list:"), _lists));
        selectors.Children.Add(Row(Label("Mode:"), _modes));
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
        header.Children.Add(selectors);
        Right(header, Row(_progress, _play));
        var actions = new WrapPanel { ItemSpacing = 8, LineSpacing = 8 };
        actions.Children.Add(Row(Command("Check answer", () => Submit(false), true),
            Command("Skip word", () => Submit(true)), Command("Show answer", Reveal)));
        var navigation = Row(Command("Previous sentence", () => Move(false)), Command("Next sentence", () => Move(true)));
        var bar = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), RowDefinitions = new RowDefinitions("Auto,Auto") };
        bar.Children.Add(actions);
        Right(bar, navigation);
        bar.SizeChanged += (_, e) =>
        {
            bool wrap = e.NewSize.Width < 650;
            Grid.SetColumnSpan(actions, wrap ? 2 : 1);
            Grid.SetRow(navigation, wrap ? 1 : 0);
            bar.RowSpacing = wrap ? 8 : 0;
        };
        var banner = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
        banner.Children.Add(new StackPanel { Spacing = 3, Children = { _completed, _detail } });
        Right(banner, Command("Restart list", Restart));
        _completion.Child = banner;
        _exercise.Children.Add(new Border { Background = Brush.Parse("#161F30"), BorderBrush = Brush.Parse("#334155"),
            BorderThickness = new Thickness(1), Padding = new Thickness(18, 16), CornerRadius = new CornerRadius(8), Child = _words });
        _exercise.Children.Add(new StackPanel { Spacing = 4, Children = { _error, _answer } });
        _exercise.Children.Add(bar);
        _exercise.Children.Add(_completion);
        var footer = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 16, 0, 0) };
        footer.Children.Add(_status);
        Right(footer, Row(Command("Save changes", Save, true), Command("Cancel", () => Reset("Changes discarded."))));
        var layout = new Grid { RowDefinitions = new RowDefinitions("*,Auto") };
        layout.Children.Add(new ScrollViewer { Content = new StackPanel { Spacing = 16, Children = { header, _empty, _exercise } } });
        Grid.SetRow(footer, 1);
        layout.Children.Add(footer);
        Content = layout;
        Sync();
    }

    private static void Right(Grid grid, Control control)
    {
        Grid.SetColumn(control, 1);
        grid.Children.Add(control);
    }

    private static TextBlock Label(string text) => new() { Text = text, VerticalAlignment = VerticalAlignment.Center,
        FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = Muted };

    private static StackPanel Row(params Control[] items)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        foreach (var item in items) row.Children.Add(item);
        return row;
    }

    private static Button Command(string label, Action run, bool primary = false)
    {
        var button = new Button { Content = label };
        if (!primary) button.Classes.Add("secondary");
        button.Click += (_, _) => run();
        return button;
    }

    private StudyList ListById(Guid id)
    {
        return WithProgress(_controller.Settings.StudyLists.FirstOrDefault(l => l.Id == id) ?? _controller.ActiveList);
    }

    private StudyList WithProgress(StudyList list)
    {
        if (_changes.Count == 0) return list;
        return list with { Sentences = list.Sentences.Select(s => _changes.TryGetValue((list.Id, s.Id), out var done)
            ? s with { IsCompleted = done } : s).ToArray() };
    }

    private void Sync(bool reset = false)
    {
        var settings = _controller.Settings;
        var list = ListById(_session?.List.Id ?? settings.ActiveListId);
        var mode = _mode ?? settings.PracticeMode;
        _loading = true;
        try
        {
            _lists.ItemsSource = settings.StudyLists.Select(l => new ComboBoxItem { Tag = l.Id, Content = l.Name }).ToArray();
            _lists.SelectedItem = _lists.Items.OfType<ComboBoxItem>().FirstOrDefault(i => Equals(i.Tag, list.Id));
            _modes.SelectedIndex = mode == PracticeMode.ListenAndWrite ? 1 : 0;
        }
        finally { _loading = false; }
        if (reset || _session is null || list.Id != _session.List.Id || mode != _session.Mode ||
            !list.Sentences.Select(s => (s.Id, s.Text, s.IsCompleted)).SequenceEqual(
                _session.List.Sentences.Select(s => (s.Id, s.Text, s.IsCompleted)))) Load(list);
    }

    private void Load(StudyList list)
    {
        _session = new ReviewPracticeSession(list, mode: _mode ?? _controller.Settings.PracticeMode,
            onSentenceCompleted: (id, done) => _changes[(list.Id, id)] = done);
        Render();
    }

    private void Save()
    {
        var settings = _controller.Settings;
        var lists = settings.StudyLists.Select(WithProgress).ToArray();
        var updated = settings with { PracticeMode = _mode ?? settings.PracticeMode, StudyLists = lists };
        _changes.Clear();
        _mode = null;
        _controller.Update(updated);
        _status.Text = "Changes saved.";
    }

    private void Reset(string message)
    {
        _changes.Clear();
        _mode = null;
        Sync(true);
        _status.Text = message;
    }

    private void Move(bool next)
    {
        if (next) _session.MoveNextSentence();
        else _session.RetestPreviousSentence();
        Render();
    }

    private void Restart()
    {
        foreach (var sentence in _session.List.Sentences) _changes[(_session.List.Id, sentence.Id)] = false;
        _session.RefreshList(ListById(_session.List.Id));
        _session.RestartList();
        Render();
    }

    private void Reveal()
    {
        if (_session.IsComplete || _session.CurrentHiddenPosition >= _session.CurrentReview.HiddenTokenIndexes.Count) return;
        var review = _session.CurrentReview;
        var token = review.Tokens[review.HiddenTokenIndexes[_session.CurrentHiddenPosition]];
        _answer.IsVisible = true;
        _answer.Text = "Answer: " + token.SourceText.Trim('.', ',', '!', '?', ';', ':');
    }

    private void Submit(bool skip)
    {
        if (_input is null || _session.IsComplete) return;
        var position = _session.CurrentHiddenPosition;
        var result = skip ? _session.SkipCurrentWord() : _session.Submit(_input.Text?.Trim() ?? "");
        if (!result.IsCorrect)
        {
            _error.IsVisible = true;
            _error.Text = result.Error ?? "Try again.";
            Reveal();
            _input.Focus();
            _input.SelectAll();
            return;
        }
        if (result.IsComplete) _session.RefreshList(ListById(_session.List.Id));
        if (skip) _skipped.Add(position);
        Render(false);
    }

    private void Render(bool newSentence = true)
    {
        if (newSentence) { _skipped.Clear(); StopAudio(); }
        _error.IsVisible = _answer.IsVisible = false;
        _status.Text = _error.Text = _answer.Text = "";
        var review = _session.CurrentReview;
        var count = _session.List.Sentences.Count;
        _progress.Text = count == 0 ? "No sentences" : $"Sentence {_session.SentenceIndex + 1} of {count}";
        _play.IsEnabled = count > 0 && _audio != null;
        _exercise.IsVisible = count > 0;
        _empty.IsVisible = count == 0;
        _words.Children.Clear();
        _input = null;
        if (count == 0) return;
        _completion.IsVisible = _session.IsComplete;
        _completed.Text = _session.IsAllSentencesCompleted ? "All sentences in this list completed!" : "Sentence completed!";
        _detail.Text = _session.IsAllSentencesCompleted ? "Great job! You have mastered all sentences in this list." : "All hidden words answered correctly.";
        int position = 0;
        foreach (var token in review.Tokens)
        {
            if (!token.IsHidden)
            {
                _words.Children.Add(new TextBlock { Text = token.SourceText, FontSize = 16,
                    Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center });
                continue;
            }
            var answered = _session.IsComplete || position < _session.CurrentHiddenPosition;
            var active = !answered && position == _session.CurrentHiddenPosition;
            var box = new TextBox { FontSize = 15, Width = Math.Clamp(token.SourceText.Length * 12 + 16, 50, 440),
                Padding = new Thickness(4, 2), MinHeight = 28, TextAlignment = TextAlignment.Center,
                Text = answered ? token.SourceText : active ? "" : "_", IsReadOnly = !active, Focusable = active,
                Foreground = answered ? _skipped.Contains(position) ? Brushes.Orange : Correct : Brushes.White };
            if (active)
            {
                _input = box;
                box.Name = "PracticeAnswer";
                box.PlaceholderText = "_";
                box.KeyDown += (_, e) =>
                {
                    if (e.Key is not (Key.Enter or Key.Space or Key.Tab)) return;
                    e.Handled = true;
                    Submit(e.Key == Key.Tab);
                };
            }
            _words.Children.Add(box);
            position++;
        }
        if (IsEffectivelyVisible) _input?.Focus();
    }

    private void OnAudio(AudioPlaybackState state) => Dispatcher.UIThread.Post(() =>
    {
        if (!_playing) return;
        _play.Content = state.IsLoading ? "…" : state.IsPlaying ? "⏹" : "🔊";
        if (!state.IsPlaying && !state.IsLoading) _playing = false;
        if (state.Error != null) _status.Text = state.Error;
    });

    public void StopAudio()
    {
        if (!_playing) return;
        _playing = false;
        _audio?.Stop();
        _play.Content = "🔊";
    }
}
