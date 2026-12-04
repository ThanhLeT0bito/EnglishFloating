using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Mac;

/// <summary>PTE Writing situation practice and saved attempt history.</summary>
public sealed class PteWritingSettingsPage : DockPanel, IDisposable
{
    private static readonly IBrush Muted = Brush.Parse("#FF94A3B8");
    private static readonly IBrush Accent = Brush.Parse("#FF38BDF8");
    private static readonly IBrush CardBg = Brush.Parse("#FF161F30");
    private static readonly IBrush CardBorder = Brush.Parse("#FF334155");
    private static readonly IBrush ErrorBrush = Brush.Parse("#FFFCA5A5");

    private readonly MacAppController _controller;
    private readonly PteWritingSession _session;
    private readonly PteWritingLibrary _library;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };

    private readonly Button _writeTabBtn = new() { Content = "Write", Margin = new Thickness(0, 0, 6, 0) };
    private readonly Button _historyTabBtn = new() { Content = "History", Classes = { "secondary" } };
    private readonly ScrollViewer _writeView = new() { VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
    private readonly ScrollViewer _historyView = new() { VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, IsVisible = false };

    private readonly RadioButton _easyLevel = new() { Content = "Easy (40–80w)", GroupName = "pte-level", IsChecked = true };
    private readonly RadioButton _mediumLevel = new() { Content = "Medium (80–120w · 9m)", GroupName = "pte-level" };
    private readonly RadioButton _hardLevel = new() { Content = "Hard (200–300w · 20m)", GroupName = "pte-level" };
    private readonly WrapPanel _topicsPanel = new() { Orientation = Orientation.Horizontal };
    private readonly Button _newBtn = new() { Content = "New situation" };
    private readonly CheckBox _timerToggle = new() { Content = "Countdown timer" };
    private readonly TextBlock _timerText = new() { VerticalAlignment = VerticalAlignment.Center, Foreground = Accent, FontWeight = FontWeight.SemiBold };

    private readonly Border _promptCard = new() { Background = CardBg, BorderBrush = CardBorder, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(12), IsVisible = false };
    private readonly TextBlock _promptTitle = new() { FontWeight = FontWeight.SemiBold, FontSize = 14, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _promptBody = new() { TextWrapping = TextWrapping.Wrap, Foreground = Brush.Parse("#FFE2E8F0"), Margin = new Thickness(0, 4, 0, 0) };
    private readonly Button _tipBtn = new() { Content = "Tip 0/3", Classes = { "secondary" }, IsVisible = false };
    private readonly StackPanel _tipsPanel = new() { Spacing = 4 };

    private readonly TextBox _answerBox = new()
    {
        AcceptsReturn = true,
        TextWrapping = TextWrapping.Wrap,
        MinHeight = 140,
        VerticalContentAlignment = VerticalAlignment.Top,
        PlaceholderText = "Write your answer here…"
    };
    private readonly TextBlock _wordCounter = new() { VerticalAlignment = VerticalAlignment.Center, Foreground = Muted, FontSize = 12 };
    private readonly Button _checkBtn = new() { Content = "Check" };
    private readonly Button _rewriteBtn = new() { Content = "Viết lại", Classes = { "secondary" }, IsVisible = false };
    private readonly TextBlock _statusText = new() { TextWrapping = TextWrapping.Wrap, Foreground = ErrorBrush };
    private readonly StackPanel _reviewPanel = new() { Spacing = 10 };
    private readonly StackPanel _historyPanel = new() { Spacing = 10, Margin = new Thickness(0, 0, 4, 0) };

    private string? _lastTopicKey;
    private DateTimeOffset? _timerStarted;
    private Guid? _deleteArmedTaskId;

    public PteWritingSettingsPage(MacAppController controller, IPteWritingCoach coach, PteWritingLibrary library, WritingHistoryBook history)
    {
        _controller = controller;
        _library = library;
        _session = new PteWritingSession(coach, library, history);
        _session.Changed += () => Dispatcher.UIThread.Post(RenderSession);
        _library.Changed += () => Dispatcher.UIThread.Post(RenderHistory);
        _timer.Tick += (_, _) => UpdateTimerLabel();

        Margin = new Thickness(20);
        var header = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
        header.Children.Add(_writeTabBtn);
        header.Children.Add(_historyTabBtn);
        SetDock(header, Dock.Top);
        Children.Add(header);

        _writeTabBtn.Click += (_, _) => SwitchTab(write: true);
        _historyTabBtn.Click += (_, _) => SwitchTab(write: false);

        _writeView.Content = BuildWriteView();
        _historyView.Content = _historyPanel;
        var host = new Grid();
        host.Children.Add(_writeView);
        host.Children.Add(_historyView);
        Children.Add(host);

        PopulateTopics();
        RenderSession();
        RenderHistory();
    }

    private Control BuildWriteView()
    {
        var body = new StackPanel { Spacing = 10, Margin = new Thickness(0, 0, 4, 0) };

        var levels = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var r in new[] { _easyLevel, _mediumLevel, _hardLevel })
        {
            r.Margin = new Thickness(0, 0, 14, 4);
            levels.Children.Add(r);
        }
        body.Children.Add(levels);
        body.Children.Add(new TextBlock { Text = "Topics (leave all unchecked for random)", FontSize = 12, Foreground = Muted });
        body.Children.Add(_topicsPanel);

        var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        _newBtn.Click += async (_, _) => await NewSituationAsync();
        controls.Children.Add(_newBtn);
        controls.Children.Add(_timerToggle);
        controls.Children.Add(_timerText);
        body.Children.Add(controls);

        var promptStack = new StackPanel { Spacing = 4 };
        promptStack.Children.Add(_promptTitle);
        promptStack.Children.Add(_promptBody);
        _promptCard.Child = promptStack;
        body.Children.Add(_promptCard);

        _tipBtn.Click += (_, _) => _session.RevealTip();
        body.Children.Add(_tipBtn);
        body.Children.Add(_tipsPanel);

        _answerBox.TextChanged += (_, _) => UpdateWordCounter();
        body.Children.Add(_answerBox);

        var actions = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto") };
        actions.Children.Add(_wordCounter);
        _rewriteBtn.Margin = new Thickness(0, 0, 8, 0);
        _rewriteBtn.Click += (_, _) =>
        {
            if (_session.Task is { } t) _session.Retry(t.Id);
            _answerBox.Text = string.Empty;
        };
        Grid.SetColumn(_rewriteBtn, 1);
        actions.Children.Add(_rewriteBtn);
        _checkBtn.Click += async (_, _) => await CheckAsync();
        Grid.SetColumn(_checkBtn, 2);
        actions.Children.Add(_checkBtn);
        body.Children.Add(actions);

        body.Children.Add(_statusText);
        body.Children.Add(_reviewPanel);
        return body;
    }

    private void SwitchTab(bool write)
    {
        _writeView.IsVisible = write;
        _historyView.IsVisible = !write;
        _writeTabBtn.Classes.Set("secondary", !write);
        _historyTabBtn.Classes.Set("secondary", write);
        if (!write) RenderHistory();
    }

    private WritingLevel CurrentLevel() =>
        _mediumLevel.IsChecked == true ? WritingLevel.Medium
        : _hardLevel.IsChecked == true ? WritingLevel.Hard
        : WritingLevel.Easy;

    private void PopulateTopics()
    {
        _topicsPanel.Children.Clear();
        var selected = _controller.Settings.SelectedWritingTopicKeys ?? [];
        foreach (var topic in WritingTopics.BuiltIn)
        {
            var check = new CheckBox
            {
                Content = topic.Name,
                IsChecked = selected.Contains(topic.Key, StringComparer.OrdinalIgnoreCase),
                Margin = new Thickness(0, 0, 12, 4)
            };
            check.IsCheckedChanged += (_, _) =>
            {
                var keys = _controller.Settings.SelectedWritingTopicKeys?.ToHashSet(StringComparer.OrdinalIgnoreCase) ?? [];
                if (check.IsChecked == true) keys.Add(topic.Key);
                else keys.Remove(topic.Key);
                _controller.Update(_controller.Settings with { SelectedWritingTopicKeys = keys.ToArray() });
            };
            _topicsPanel.Children.Add(check);
        }
    }

    private async Task NewSituationAsync()
    {
        StopTimer();
        _session.Language = _controller.Settings.WritingExplanationLanguage;
        _session.TimerOn = _timerToggle.IsChecked == true;
        var topic = PteWritingPresentation.NextTopic(_controller.Settings, _lastTopicKey, Random.Shared);
        _lastTopicKey = topic.Key;
        await _session.NewSituationAsync(topic, CurrentLevel());
        if (_session.State == PteWritingState.Writing)
        {
            _answerBox.Text = string.Empty;
            StartTimerIfEnabled();
        }
    }

    private async Task CheckAsync()
    {
        StopTimer();
        _session.Language = _controller.Settings.WritingExplanationLanguage;
        _session.TimerOn = _timerToggle.IsChecked == true;
        await _session.CheckAsync(_answerBox.Text ?? string.Empty);
    }

    private void StartTimerIfEnabled()
    {
        if (_timerToggle.IsChecked != true || _session.Task is null) { _timerText.Text = string.Empty; return; }
        var limit = PteTaskRules.Format(_session.Task.Level).Minutes * 60;
        if (limit <= 0) { _timerText.Text = string.Empty; return; }
        _timerStarted = DateTimeOffset.Now;
        _timer.Start();
        UpdateTimerLabel();
    }

    private void StopTimer()
    {
        _timer.Stop();
        _timerStarted = null;
    }

    private void UpdateTimerLabel()
    {
        if (_timerStarted is null || _session.Task is null) { _timerText.Text = string.Empty; return; }
        var limit = PteTaskRules.Format(_session.Task.Level).Minutes * 60;
        var elapsed = (int)(DateTimeOffset.Now - _timerStarted.Value).TotalSeconds;
        _timerText.Text = PteWritingPresentation.TimerText(Math.Max(0, limit - elapsed));
    }

    private void UpdateWordCounter()
    {
        var level = _session.Task?.Level ?? CurrentLevel();
        var words = PteTaskRules.CountWords(_answerBox.Text ?? string.Empty);
        var state = PteTaskRules.RangeState(words, level);
        _wordCounter.Text = PteWritingPresentation.CounterText(words, level);
        _wordCounter.Foreground = Brush.Parse(PteWritingPresentation.RangeColor(state));
    }

    private void RenderSession()
    {
        var busy = _session.State is PteWritingState.Generating or PteWritingState.Reviewing;
        _newBtn.IsEnabled = !busy;
        _checkBtn.IsEnabled = !busy && _session.Task is not null;
        _rewriteBtn.IsVisible = _session.State == PteWritingState.Reviewed;

        _statusText.Text = _session.State switch
        {
            PteWritingState.Generating => "Generating a new situation…",
            PteWritingState.Reviewing => "Reviewing your answer…",
            PteWritingState.Error => _session.Error ?? PteWritingSession.UnexpectedErrorMessage,
            _ => string.Empty
        };
        _statusText.Foreground = _session.State == PteWritingState.Error ? ErrorBrush : Accent;

        if (_session.Task is { } task)
        {
            _promptCard.IsVisible = true;
            _promptTitle.Text = $"{task.TopicName} · {task.Level}";
            _promptBody.Text = task.Situation;
            var tiers = WritingTipRules.AvailableTiers(task.Tips);
            _tipBtn.IsVisible = tiers.Count > 0;
            _tipBtn.Content = PteWritingPresentation.TipButtonText(_session.TipsRevealed, tiers.Count);
            _tipBtn.IsEnabled = _session.TipsRevealed < tiers.Count && !busy;
            _tipsPanel.Children.Clear();
            for (var i = 0; i < Math.Min(_session.TipsRevealed, tiers.Count); i++)
                _tipsPanel.Children.Add(new TextBlock { Text = $"• {tiers[i]}", TextWrapping = TextWrapping.Wrap, Foreground = Accent, FontSize = 12 });
        }
        else
        {
            _promptCard.IsVisible = false;
            _tipBtn.IsVisible = false;
            _tipsPanel.Children.Clear();
        }

        UpdateWordCounter();
        _reviewPanel.Children.Clear();
        if (_session.LastAttempt is { } attempt && _session.Task is { } reviewedTask)
            RenderReview(_reviewPanel, attempt, reviewedTask.Level);
    }

    private void RenderReview(StackPanel target, PteAttempt attempt, WritingLevel level)
    {
        var model = PteWritingPresentation.ReviewView(level, attempt);
        var header = new StackPanel { Spacing = 4 };
        header.Children.Add(new TextBlock { Text = $"Score: {model.Score}", FontSize = 18, FontWeight = FontWeight.Bold, Foreground = Accent });
        if (!string.IsNullOrWhiteSpace(model.Comment))
            header.Children.Add(new TextBlock { Text = model.Comment, TextWrapping = TextWrapping.Wrap, Foreground = Brushes.White });
        if (!string.IsNullOrWhiteSpace(model.CapWarning))
            header.Children.Add(new TextBlock { Text = model.CapWarning, TextWrapping = TextWrapping.Wrap, Foreground = ErrorBrush, FontSize = 12 });
        foreach (var c in model.Criteria)
            header.Children.Add(new TextBlock { Text = $"• {c.Label}: {c.Value}", FontSize = 12, Foreground = Muted });
        target.Children.Add(Card(header));

        if (model.MistakeGroups.Count > 0)
        {
            var stack = new StackPanel { Spacing = 6 };
            stack.Children.Add(new TextBlock { Text = "Mistakes", FontWeight = FontWeight.SemiBold, Foreground = Accent });
            foreach (var group in model.MistakeGroups)
            {
                stack.Children.Add(new TextBlock { Text = group.Label, FontWeight = FontWeight.SemiBold, FontSize = 12, Foreground = Brushes.White });
                foreach (var item in group.Items)
                    stack.Children.Add(new TextBlock { Text = $"  {item.Original} → {item.Suggestion} ({item.Explanation})", TextWrapping = TextWrapping.Wrap, FontSize = 12, Foreground = Muted });
            }
            target.Children.Add(Card(stack));
        }

        if (model.Tenses.Count > 0)
        {
            var stack = new StackPanel { Spacing = 4 };
            stack.Children.Add(new TextBlock { Text = "Tense guide", FontWeight = FontWeight.SemiBold, Foreground = Accent });
            foreach (var t in model.Tenses)
                stack.Children.Add(new TextBlock
                {
                    Text = string.IsNullOrEmpty(t.Used) ? $"• {t.Text}" : $"• {t.Text} ({t.Used})",
                    TextWrapping = TextWrapping.Wrap,
                    FontSize = 12,
                    Foreground = string.IsNullOrEmpty(t.Used) ? Brush.Parse("#FF4ADE80") : Brush.Parse("#FFFBBF24")
                });
            target.Children.Add(Card(stack));
        }

        if (!string.IsNullOrWhiteSpace(model.ImprovedText))
        {
            var stack = new StackPanel { Spacing = 4 };
            stack.Children.Add(new TextBlock { Text = "Improved version", FontWeight = FontWeight.SemiBold, Foreground = Accent });
            stack.Children.Add(new TextBlock { Text = model.ImprovedText, TextWrapping = TextWrapping.Wrap, Foreground = Brushes.White, FontSize = 13 });
            target.Children.Add(Card(stack));
        }

        if (!string.IsNullOrWhiteSpace(model.ModelAnswer))
        {
            var stack = new StackPanel { Spacing = 4 };
            stack.Children.Add(new TextBlock { Text = "Model answer", FontWeight = FontWeight.SemiBold, Foreground = Accent });
            stack.Children.Add(new TextBlock { Text = model.ModelAnswer, TextWrapping = TextWrapping.Wrap, Foreground = Brush.Parse("#FFE2E8F0"), FontSize = 13 });
            target.Children.Add(Card(stack));
        }
    }

    private void RenderHistory()
    {
        _historyPanel.Children.Clear();
        var tasks = _library.Current.Tasks;
        if (tasks.Count == 0)
        {
            _historyPanel.Children.Add(new TextBlock { Text = "No saved PTE Writing situations yet.", Foreground = Muted });
            return;
        }
        foreach (var task in tasks)
        {
            var stack = new StackPanel { Spacing = 6 };
            stack.Children.Add(new TextBlock { Text = $"{task.TopicName} · {task.Level}", FontWeight = FontWeight.SemiBold, Foreground = Accent });
            stack.Children.Add(new TextBlock { Text = task.Situation, TextWrapping = TextWrapping.Wrap, Foreground = Brushes.White, FontSize = 12 });
            var trend = PteWritingPresentation.TrendText(task);
            if (!string.IsNullOrWhiteSpace(trend))
                stack.Children.Add(new TextBlock { Text = $"Scores: {trend}", Foreground = Brush.Parse("#FF34D399"), FontSize = 12 });
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            var rewrite = new Button { Content = "Viết lại", Classes = { "secondary" } };
            rewrite.Click += (_, _) =>
            {
                _session.Retry(task.Id);
                _answerBox.Text = string.Empty;
                SwitchTab(write: true);
            };
            row.Children.Add(rewrite);
            var del = new Button { Content = _deleteArmedTaskId == task.Id ? "Confirm delete" : "Delete", Classes = { "secondary" } };
            del.Click += (_, _) =>
            {
                if (_deleteArmedTaskId != task.Id) { _deleteArmedTaskId = task.Id; RenderHistory(); return; }
                _deleteArmedTaskId = null;
                _library.DeleteTask(task.Id);
            };
            row.Children.Add(del);
            stack.Children.Add(row);
            _historyPanel.Children.Add(Card(stack));
        }
    }

    private static Border Card(Control child) => new()
    {
        Background = CardBg,
        BorderBrush = CardBorder,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(8),
        Padding = new Thickness(12),
        Child = child
    };

    public void Dispose()
    {
        _timer.Stop();
        _session.Dispose();
    }
}
