using Avalonia;
using static PteFloatingSentence.Mac.SettingsUi;
using Avalonia.Controls.Documents;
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

    private readonly RadioButton _easyLevel = new() { Content = "Easy", GroupName = "pte-level", IsChecked = true };
    private readonly RadioButton _mediumLevel = new() { Content = "Medium", GroupName = "pte-level" };
    private readonly RadioButton _hardLevel = new() { Content = "Hard", GroupName = "pte-level" };
    private readonly WrapPanel _topicsPanel = new() { Orientation = Orientation.Horizontal };
    private readonly Button _newBtn = new() { Content = "New situation" };
    private readonly CheckBox _timerToggle = new() { Content = "Countdown timer" };
    private readonly TextBlock _timerText = new() { VerticalAlignment = VerticalAlignment.Center, Foreground = Accent, FontWeight = FontWeight.SemiBold };

    private readonly Border _promptCard = new() { Background = CardBg, BorderBrush = CardBorder, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(12), IsVisible = false };
    private readonly TextBlock _promptTitle = new() { FontWeight = FontWeight.SemiBold, FontSize = 18, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _promptBody = new() { TextWrapping = TextWrapping.Wrap, Foreground = Brush.Parse("#FFE2E8F0"), Margin = new Thickness(0, 4, 0, 0) };
    private readonly Button _tipBtn = new() { Content = "Tip 0/3", Classes = { "secondary" }, IsVisible = false };
    private readonly StackPanel _tipsPanel = new() { Spacing = 4 };

    private readonly TextBox _answerBox = new()
    {
        AcceptsReturn = true,
        TextWrapping = TextWrapping.Wrap,
        MinHeight = 150, MaxHeight = 300,
        VerticalContentAlignment = VerticalAlignment.Top,
        PlaceholderText = "Write your answer here…"
    };
    private readonly TextBlock _wordCounter = new() { VerticalAlignment = VerticalAlignment.Center, Foreground = Muted, FontSize = 12 };
    private readonly Button _checkBtn = new() { Content = "Check" };
    private readonly Button _rewriteBtn = new() { Content = "Write again", Classes = { "secondary" }, IsVisible = false };
    private readonly TextBlock _statusText = new() { TextWrapping = TextWrapping.Wrap, Foreground = ErrorBrush };
    private readonly StackPanel _reviewPanel = new() { Spacing = 10 };
    private readonly StackPanel _historyPanel = new() { Spacing = 10, Margin = new Thickness(0, 0, 4, 0) };

    private readonly TextBlock _format = Copy("", 13, Sky, true);
    private readonly TextBlock _points = Copy("");
    private readonly TextBlock _translation = Copy("");
    private readonly Expander _translated = new() { Header = "Vietnamese translation", HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly Expander _previous = new() { Header = "Previous attempt", HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly ComboBox _filter = new() { ItemsSource = new[] { "All levels", "Easy", "Medium", "Hard" }, SelectedIndex = 0 };
    private readonly CheckBox _notPassed = new() { Content = "Not passed" };
    private readonly StackPanel _details = Column();
    private Guid? _selected;
    public event Action<WritingLevel>? AttemptChecked;
    private string? _lastTopicKey;
    private DateTimeOffset? _timerStarted;
    private Guid? _deleteArmedTaskId;

    public PteWritingSettingsPage(MacAppController controller, IPteWritingCoach coach, PteWritingLibrary library, WritingHistoryBook history)
    {
        _controller = controller;
        _library = library;
        _session = new PteWritingSession(coach, library, history);
        _session.Changed += SessionChanged;
        _library.Changed += HistoryChanged;
        _timer.Tick += (_, _) => UpdateTimerLabel();

        _filter.SelectionChanged += (_, _) => RenderHistory();
        _notPassed.IsCheckedChanged += (_, _) => RenderHistory();
        var header = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
        header.Children.Add(_writeTabBtn);
        header.Children.Add(_historyTabBtn);
        SetDock(header, Dock.Top);
        Children.Add(header);

        _writeTabBtn.Click += (_, _) => SwitchTab(write: true);
        _historyTabBtn.Click += (_, _) => SwitchTab(write: false);

        _writeView.Content = BuildWriteView();
        var sidebar = Column(Flow(_filter, _notPassed), _historyPanel);
        var split = Pair(new ScrollViewer { Content = sidebar }, new ScrollViewer { Content = _details }, "280,*");
        split.SizeChanged += (_, e) => split.ColumnDefinitions[0].Width = new GridLength(e.NewSize.Width < 700 ? 190 : 280);
        _historyView.VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled;
        _historyView.Content = split;
        var host = new Grid();
        host.Children.Add(_writeView);
        host.Children.Add(_historyView);
        Children.Add(host);

        AttachedToVisualTree += (_, _) => PopulateTopics();
        RenderSession();
        RenderHistory();
    }

    private void SessionChanged() => Dispatcher.UIThread.Post(RenderSession);
    private void HistoryChanged()
    {
        if (_historyView.IsVisible) Dispatcher.UIThread.Post(RenderHistory);
    }

    private Control BuildWriteView()
    {
        var body = new StackPanel { Spacing = 10, Margin = new Thickness(0, 0, 4, 0) };

        var levels = Flow(_easyLevel, _mediumLevel, _hardLevel, _newBtn);
        foreach (var level in new[] { _easyLevel, _mediumLevel, _hardLevel })
            level.IsCheckedChanged += (_, _) => UpdateWordCounter();
        _newBtn.Click += async (_, _) =>
        {
            try { await NewSituationAsync(); }
            catch (Exception ex) { _statusText.Text = ex.Message; }
        };
        body.Children.Add(PanelCard(Column(Heading("Topics and level"),
            Hint("Pick one or more topics. Leave all unselected for a random topic."), _topicsPanel, levels)));
        _translated.Content = _translation;
        _promptCard.Child = Column(_format, _promptTitle, _promptBody, _translated, _points);
        _promptCard.Background = Brush.Parse("#111827");
        body.Children.Add(_promptCard);
        _tipBtn.Click += (_, _) => _session.RevealTip();
        body.Children.Add(Flow(_tipBtn, _timerToggle, _timerText));
        body.Children.Add(_tipsPanel);
        _timerToggle.IsCheckedChanged += (_, _) =>
        {
            _session.TimerOn = _timerToggle.IsChecked == true;
            if (!_session.TimerOn) StopTimer();
            else if (_answerBox.Text?.Length > 0) StartTimerIfEnabled();
        };
        _answerBox.TextChanged += (_, _) =>
        {
            if (_answerBox.Text?.Length > 0 && _session.State == PteWritingState.Writing)
                StartTimerIfEnabled();
            UpdateWordCounter();
        };
        body.Children.Add(_answerBox);
        body.Children.Add(_previous);

        var actions = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto") };
        actions.Children.Add(_wordCounter);
        _rewriteBtn.Margin = new Thickness(0, 0, 8, 0);
        _rewriteBtn.Click += (_, _) =>
        {
            if (_session.Task is { } t) Rewrite(t);
        };
        Grid.SetColumn(_rewriteBtn, 1);
        actions.Children.Add(_rewriteBtn);
        _checkBtn.Click += async (_, _) =>
        {
            try { await CheckAsync(); }
            catch (Exception ex) { _statusText.Text = ex.Message; }
        };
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

    internal async Task StartRoadmapAsync(WritingLevel level)
    {
        SwitchTab(true);
        if (_session.State is PteWritingState.Generating or PteWritingState.Reviewing ||
            (_session.State == PteWritingState.Writing && _session.Task?.Level == level)) return;
        SelectLevel(level);
        await NewSituationAsync();
    }

    public void SelectLevel(WritingLevel level)
    {
        SwitchTab(true);
        (level == WritingLevel.Hard ? _hardLevel : level == WritingLevel.Medium ? _mediumLevel : _easyLevel).IsChecked = true;
        _writeView.Offset = default;
    }

    private void Rewrite(PteTask task)
    {
        StopTimer();
        _session.Retry(task.Id);
        _answerBox.Text = "";
        _previous.IsExpanded = false;
        SelectLevel(task.Level);
    }

    private WritingLevel CurrentLevel() =>
        _mediumLevel.IsChecked == true ? WritingLevel.Medium
        : _hardLevel.IsChecked == true ? WritingLevel.Hard
        : WritingLevel.Easy;

    private void PopulateTopics()
    {
        _topicsPanel.Children.Clear();
        var selected = _controller.Settings.SelectedWritingTopicKeys ?? [];
        foreach (var topic in WritingTopics.BuiltIn.Concat(_controller.Settings.CustomWritingTopics))
        {
            var check = new Avalonia.Controls.Primitives.ToggleButton
            {
                Content = topic.Name,
                IsChecked = selected.Contains(topic.Key, StringComparer.OrdinalIgnoreCase),
                Margin = new Thickness(0, 0, 6, 6), FontSize = 12, Padding = new Thickness(10, 5), MinHeight = 26, CornerRadius = new CornerRadius(13)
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
            _selected = _session.Task?.Id;
            _answerBox.Text = string.Empty;
            _translated.IsExpanded = false;
            _previous.IsExpanded = false;
        }
    }

    private async Task CheckAsync()
    {
        StopTimer();
        _session.Language = _controller.Settings.WritingExplanationLanguage;
        _session.TimerOn = _timerToggle.IsChecked == true;
        await _session.CheckAsync(_answerBox.Text ?? string.Empty);
        if (_session.State == PteWritingState.Reviewed && _session.Task is { } reviewed)
            AttemptChecked?.Invoke(reviewed.Level);
    }

    private void StartTimerIfEnabled()
    {
        if (_timerToggle.IsChecked != true || _session.Task is null) { _timerText.Text = string.Empty; return; }
        var limit = PteTaskRules.Format(_session.Task.Level).Minutes * 60;
        if (limit <= 0) { _timerText.Text = string.Empty; return; }
        if (_timerStarted != null || _session.State != PteWritingState.Writing) return;
        _session.NoteTyping();
        _timerStarted = DateTimeOffset.Now;
        _timer.Start();
        UpdateTimerLabel();
    }

    private void StopTimer()
    {
        _timer.Stop();
        _timerStarted = null;
        _timerText.Text = "";
    }

    private void UpdateTimerLabel()
    {
        if (_timerStarted is null || _session.Task is null) { _timerText.Text = string.Empty; return; }
        var limit = PteTaskRules.Format(_session.Task.Level).Minutes * 60;
        var elapsed = (int)(DateTimeOffset.Now - _timerStarted.Value).TotalSeconds;
        var remaining = Math.Max(0, limit - elapsed);
        _timerText.Text = PteWritingPresentation.TimerText(remaining);
        if (remaining == 0) _timer.Stop();
    }

    private void UpdateWordCounter()
    {
        var level = _session.Task?.Level ?? CurrentLevel();
        var words = PteTaskRules.CountWords(_answerBox.Text ?? string.Empty);
        var state = PteTaskRules.RangeState(words, level);
        var format = PteTaskRules.Format(level);
        _format.Text = $"{format.Name} · {format.MinWords}–{format.MaxWords} words · {format.Minutes} min";
        _wordCounter.Text = PteWritingPresentation.CounterText(words, level);
        _wordCounter.Foreground = Brush.Parse(PteWritingPresentation.RangeColor(state));
    }

    private void RenderSession()
    {
        var busy = _session.State is PteWritingState.Generating or PteWritingState.Reviewing;
        _newBtn.IsEnabled = !busy;
        _checkBtn.IsEnabled = !busy && _session.Task is not null && _session.State != PteWritingState.Reviewed;
        _answerBox.IsReadOnly = !_checkBtn.IsEnabled;
        _answerBox.PlaceholderText = _session.Task == null ? "Choose New situation to begin." : "Write your answer here…";
        _previous.IsVisible = _session.PreviousAttempt != null && _session.State != PteWritingState.Reviewed;
        _previous.Content = Copy(_session.PreviousAttempt?.Text);
        _rewriteBtn.IsVisible = _session.State == PteWritingState.Reviewed;

        _statusText.Text = _session.State switch
        {
            PteWritingState.Generating => "Generating a new situation…",
            PteWritingState.Reviewing => "Reviewing your answer…",
            PteWritingState.Error => _session.Error ?? PteWritingSession.UnexpectedErrorMessage,
            _ => string.Empty
        };
        _statusText.Foreground = _session.State == PteWritingState.Error ? ErrorBrush : Accent;

        _promptCard.IsVisible = true;
        _promptTitle.IsVisible = _promptBody.IsVisible = _session.Task != null;
        if (_session.Task is { } task)
        {
            _promptTitle.Text = task.Title;
            _points.Text = string.Join("\n", task.Points.Select((point, i) => $"{i + 1}. {point}"));
            _points.IsVisible = task.Points.Count > 0;
            _translation.Text = task.VietnameseTranslation;
            _translated.IsVisible = !string.IsNullOrWhiteSpace(task.VietnameseTranslation);
            _promptBody.Text = task.Situation;
            var tiers = WritingTipRules.AvailableTiers(task.Tips);
            _tipBtn.IsVisible = tiers.Count > 0;
            _tipBtn.Content = PteWritingPresentation.TipButtonText(_session.TipsRevealed, tiers.Count);
            _tipBtn.IsEnabled = _session.TipsRevealed < tiers.Count && !busy;
            _tipsPanel.Children.Clear();
            foreach (var tip in PteWritingPresentation.RevealedTips(task.Tips, _session.TipsRevealed))
                _tipsPanel.Children.Add(new TextBlock { Text = tip, TextWrapping = TextWrapping.Wrap, Foreground = Accent, FontSize = 12 });
        }
        else
        {
            _translated.IsVisible = _points.IsVisible = false;
            _tipBtn.IsVisible = false;
            _tipsPanel.Children.Clear();
        }

        _tipsPanel.IsVisible = _tipsPanel.Children.Count > 0;
        _statusText.IsVisible = !string.IsNullOrEmpty(_statusText.Text);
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
        if (model.Sentences.Count > 0)
        {
            var sentences = Column(Heading("Sentence review"));
            foreach (var sentence in model.Sentences)
            {
                var text = Copy("");
                text.Inlines!.Add(new Run($"{sentence.Number}.  "));
                foreach (var segment in sentence.Segments)
                {
                    var run = new Run(segment.Text) { Foreground = segment.IsMistake ? Error : Primary };
                    text.Inlines!.Add(run);
                }
                sentences.Children.Add(text);
                if (!sentence.IsCorrect) sentences.Children.Add(Copy(sentence.Corrected, 13, Success));
            }
            target.Children.Add(Card(sentences));
        }
        if (model.Plan.Count > 0 || !string.IsNullOrWhiteSpace(model.StructureComment))
        {
            var plan = Column(Heading("Plan vs your answer"), Copy(model.StructureComment));
            foreach (var step in model.Plan)
            {
                plan.Children.Add(Copy($"{step.Number}. {step.Step} · {step.Status}", 13, Brush.Parse(PteWritingPresentation.PlanStatusColor(step.Status)), true));
                plan.Children.Add(Copy(step.Says));
                plan.Children.Add(Hint(step.LearnerText));
                plan.Children.Add(Hint($"{step.Tense}  {step.Example}"));
            }
            target.Children.Add(Card(plan));
        }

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
        _details.Children.Clear();
        WritingLevel? level = _filter.SelectedIndex switch { 1 => WritingLevel.Easy, 2 => WritingLevel.Medium, 3 => WritingLevel.Hard, _ => null };
        var tasks = _library.Grouped(level, _notPassed.IsChecked == true).SelectMany(g => g.Tasks).ToList();
        var selected = tasks.FirstOrDefault(t => t.Id == _selected) ?? tasks.FirstOrDefault();
        if (selected == null)
        {
            _historyPanel.Children.Add(Hint(_library.Current.Tasks.Count == 0 ? "No saved PTE Writing situations yet." : "No matching situations."));
            return;
        }
        _selected = selected.Id;
        foreach (var task in tasks)
        {
            var button = Command("", () => { _selected = task.Id; _deleteArmedTaskId = null; RenderHistory(); });
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            var latest = task.Attempts.MaxBy(a => a.At);
            button.Content = Column(Copy(task.Title, 13, task == selected ? Sky : Primary, true),
                Hint($"{task.TopicName} · {task.Level} · {task.Attempts.Count} attempts"),
                Hint($"Best {PteTaskRules.Best(task)} · latest {PteTaskRules.Latest(task)} · Tip {latest?.TipsOpened ?? 0}/3"),
                Hint($"{latest?.At ?? task.CreatedAt:g}  {PteWritingPresentation.TrendText(task)}"));
            button.BorderThickness = new Thickness(1);
            button.BorderBrush = task == selected ? Sky : CardBorder;
            _historyPanel.Children.Add(button);
        }
        var del = Command(_deleteArmedTaskId == selected.Id ? "Confirm delete" : "Delete", () =>
        {
            if (_deleteArmedTaskId != selected.Id) { _deleteArmedTaskId = selected.Id; RenderHistory(); return; }
            _deleteArmedTaskId = null;
            if (_session.Task?.Id == selected.Id) { StopTimer(); _session.Reset(); _answerBox.Text = ""; }
            _library.DeleteTask(selected.Id);
        }, "danger");
        var actions = Flow(Command("Write again", () => Rewrite(selected), ""), del);
        _details.Children.Add(PanelCard(Column(Heading(selected.Title), Copy(selected.Situation),
            Hint(PteWritingPresentation.RepeatedText(selected)), actions)));
        if (selected.Attempts.Count == 0) _details.Children.Add(Hint("No attempts yet."));
        foreach (var attempt in selected.Attempts.Reverse())
        {
            var content = Column(Copy(attempt.Text));
            RenderReview(content, attempt, selected.Level);
            _details.Children.Add(new Expander { Header = $"{attempt.At:yyyy-MM-dd HH:mm} · {attempt.OverallScore}/100 · {attempt.WordCount} words",
                Content = content, HorizontalAlignment = HorizontalAlignment.Stretch });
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
        _library.Changed -= HistoryChanged;
        _session.Changed -= SessionChanged;
        _session.Dispose();
    }
}
