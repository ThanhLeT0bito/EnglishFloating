using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;
using Brush = System.Windows.Media.Brush;
using UserControl = System.Windows.Controls.UserControl;

namespace PteFloatingSentence.Windows;

/// <summary>PTE Writing situation practice and saved attempt history.</summary>
public partial class PteWritingPage : UserControl, IDisposable
{
    private StudyListDraft? _draft;
    private PteWritingSession? _session;
    private PteWritingLibrary? _library;
    private WritingHistoryBook? _history;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private bool _initialized;
    private bool _disposed;
    private bool _rendering;
    private bool _deleteArmed;
    private Guid? _selectedTaskId;
    private DateTimeOffset? _timerStarted;
    private PteWritingState _renderedState = PteWritingState.Idle;
    private string? _lastTopicKey;
    private PteAttempt? _reviewedAttempt;

    public PteWritingPage()
    {
        InitializeComponent();
        _timer.Tick += Timer_Tick;
        IsVisibleChanged += Page_IsVisibleChanged;
    }

    public PteWritingSession? Session => _session;
    public bool TimerIsRunning => _timer.IsEnabled;
    public WritingLevel SelectedLevel => CurrentLevel();
    public event Action<PteAttempt>? AttemptChecked;

    public void Initialize(StudyListDraft draft, IPteWritingCoach coach, PteWritingLibrary library, WritingHistoryBook history)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_initialized) throw new InvalidOperationException("PTE Writing page is already initialized.");
        _initialized = true;
        _draft = draft ?? throw new ArgumentNullException(nameof(draft));
        _library = library ?? throw new ArgumentNullException(nameof(library));
        _history = history ?? throw new ArgumentNullException(nameof(history));
        _session = new PteWritingSession(coach ?? throw new ArgumentNullException(nameof(coach)), library, history);
        _session.Changed += Session_Changed;
        _library.Changed += Library_Changed;
        _history.Changed += History_Changed;
        PopulateTopics();
        ApplyLanguageSetting();
        RenderSession();
        RenderHistory();
    }

    public void SetLevel(WritingLevel level)
    {
        EasyLevel.IsChecked = level == WritingLevel.Easy;
        MediumLevel.IsChecked = level == WritingLevel.Medium;
        HardLevel.IsChecked = level == WritingLevel.Hard;
    }

    public async Task StartRoadmapAsync(WritingLevel level)
    {
        SetLevel(level);
        await NewSituationAsync();
    }

    public void RevealNextTip() => _session?.RevealTip();

    public async void CheckCurrentText() => await CheckAsync();

    private async Task CheckAsync()
    {
        StopTimer();
        if (_session is null) return;
        ApplyLanguageSetting();
        await _session.CheckAsync(AnswerBox.Text);
        if (_session.LastAttempt is { } attempt && _session.State == PteWritingState.Reviewed) AttemptChecked?.Invoke(attempt);
    }

    public async Task NewSituationAsync()
    {
        StopTimer();
        if (_draft is null || _session is null) return;
        ApplyLanguageSetting();
        var topic = PteWritingPresentation.NextTopic(_draft.Settings, _lastTopicKey, Random.Shared);
        _lastTopicKey = topic.Key;
        // A successful New situation is a fresh attempt even when the page last rendered Writing; a failed one is
        // Idle → Error and keeps the box.
        _renderedState = PteWritingState.Idle;
        await _session.NewSituationAsync(topic, CurrentLevel());
    }

    /// <summary>Reads the languages from the settings, which can change while this page is open.</summary>
    private void ApplyLanguageSetting()
    {
        if (_draft is null || _session is null) return;
        _session.Language = _draft.Settings.WritingExplanationLanguage;
        _session.NativeLanguage = _draft.Settings.NativeLanguage;
    }

    /// <summary>
    /// One toggle chip per topic, selected from the same setting as the Writing page. Rebuilt when the page is shown,
    /// so topics added or picked on the Writing page appear here. Each chip's Click handler lives only as long as the
    /// chip: clearing the panel drops both, and the page holds no reference to old chips.
    /// </summary>
    private void PopulateTopics()
    {
        if (_draft is null) return;
        TopicPanel.Children.Clear();
        var selected = _draft.Settings.SelectedWritingTopicKeys.ToHashSet(StringComparer.Ordinal);
        foreach (var topic in WritingTopicRules.AllTopics(_draft.Settings))
        {
            var chip = new ToggleButton
            {
                Content = topic.Name,
                Tag = topic.Key,
                IsChecked = selected.Contains(topic.Key),
                Margin = new Thickness(0, 0, 8, 8),
                Style = (Style)FindResource("TopicChipStyle")
            };
            chip.Click += TopicChip_Click;
            TopicPanel.Children.Add(chip);
        }
    }

    private void TopicChip_Click(object sender, RoutedEventArgs e)
    {
        if (_draft is null || sender is not ToggleButton { Tag: string key } chip) return;
        var isSelected = _draft.Settings.SelectedWritingTopicKeys.Contains(key, StringComparer.Ordinal);
        if (isSelected != (chip.IsChecked == true)) _draft.ToggleWritingTopic(key);
    }

    private WritingLevel CurrentLevel() => HardLevel.IsChecked == true ? WritingLevel.Hard : MediumLevel.IsChecked == true ? WritingLevel.Medium : WritingLevel.Easy;

    private void Session_Changed() => Dispatcher.InvokeAsync(RenderSession);
    private void Library_Changed() => Dispatcher.InvokeAsync(RenderHistory);
    private void History_Changed() { }

    private void RenderSession()
    {
        if (_disposed || _session is null) return;
        var task = _session.Task;
        var level = task?.Level ?? CurrentLevel();
        var format = PteTaskRules.Format(level);
        FormatText.Text = $"{format.Name} · {format.MinWords}–{format.MaxWords} words · {format.Minutes} min";
        SituationTitle.Text = task?.Title ?? string.Empty;
        SituationText.Text = task?.Situation ?? string.Empty;
        TranslationText.Text = task?.VietnameseTranslation ?? string.Empty;
        TranslationExpander.Header = $"{MeaningLanguages.FindNative(task?.TranslationLanguage).Name} translation";
        TranslationExpander.Visibility = task is { VietnameseTranslation.Length: > 0 } ? Visibility.Visible : Visibility.Collapsed;
        PointsList.ItemsSource = task?.Points.Select((point, i) => $"{i + 1}. {point}").ToList() ?? [];
        TipButton.Content = PteWritingPresentation.TipButtonText(_session.TipsRevealed, _session.AvailableTips);
        TipButton.IsEnabled = task is not null && _session.TipsRevealed < _session.AvailableTips;
        TipsList.ItemsSource = task is null ? [] : PteWritingPresentation.RevealedTips(task.Tips, _session.TipsRevealed);
        // "Bài trước" is the attempt before this one, so it only makes sense while writing again (after Viết lại);
        // once checked, the newest saved attempt is the one just reviewed.
        var previousAttempt = _session.State == PteWritingState.Writing ? _session.PreviousAttempt : null;
        PreviousAttemptBox.Visibility = previousAttempt is null ? Visibility.Collapsed : Visibility.Visible;
        PreviousAttemptText.Text = previousAttempt is { } old ? $"{old.At:g} · {old.WordCount} words · {old.OverallScore}/100\n{old.Text}" : string.Empty;
        // The box is the learner's: the session's submitted text is copied into it only on a state transition that
        // starts or ends a check (a fresh Writing after New situation or Viết lại, Writing/Reviewing → Error,
        // Reviewing → Reviewed). A same-state re-render (a tip, a failed New situation's Error) never touches it,
        // so edits made after an error survive.
        var previousState = _renderedState;
        var state = _session.State;
        _renderedState = state;
        if (ShouldCopySubmittedText(previousState, state) && AnswerBox.Text != (_session.Text ?? string.Empty))
        {
            _rendering = true;
            try { AnswerBox.Text = _session.Text ?? string.Empty; }
            finally { _rendering = false; }
        }
        var words = PteTaskRules.CountWords(AnswerBox.Text);
        CounterText.Text = PteWritingPresentation.CounterText(words, level);
        CounterText.Foreground = (Brush)new BrushConverter().ConvertFromString(PteWritingPresentation.RangeColor(PteTaskRules.RangeState(words, level)))!;
        ErrorText.Text = _session.Error ?? string.Empty;
        var busy = _session.IsBusy;
        AnswerBox.IsEnabled = task is not null && !busy && _session.State != PteWritingState.Reviewed;
        // A reviewed text is checked once; Viết lại starts the next attempt.
        CheckButton.IsEnabled = task is not null && _session.State is PteWritingState.Writing or PteWritingState.Error;
        ReviewPanel.Visibility = _session.Review is null ? Visibility.Collapsed : Visibility.Visible;
        if (_session.Review is not null && task is not null && _session.LastAttempt is { } attempt)
            RenderReview(task.Level, attempt);
        else if (_session.Review is null && _reviewedAttempt is not null)
        {
            // Write again / New situation: drop the old review's controls.
            _reviewedAttempt = null;
            ReviewPanel.Review = null;
        }
        if (_session.State != PteWritingState.Writing) StopTimer();
    }

    private static bool ShouldCopySubmittedText(PteWritingState previous, PteWritingState state) =>
        previous != state && state switch
        {
            PteWritingState.Writing => true,
            PteWritingState.Error or PteWritingState.Reviewed => previous is PteWritingState.Writing or PteWritingState.Reviewing,
            _ => false
        };

    /// <summary>
    /// Shows the attempt's review. The panel is rebuilt only for a new attempt, so a same-state re-render keeps
    /// what the learner opened (e.g. the model answer).
    /// </summary>
    private void RenderReview(WritingLevel level, PteAttempt attempt)
    {
        if (ReferenceEquals(_reviewedAttempt, attempt)) return;
        _reviewedAttempt = attempt;
        ReviewPanel.Review = PteWritingPresentation.ReviewView(level, attempt);
    }

    private void RenderHistory()
    {
        if (_disposed || _library is null) return;
        var level = HistoryLevel.SelectedIndex switch { 1 => WritingLevel.Easy, 2 => WritingLevel.Medium, 3 => WritingLevel.Hard, _ => (WritingLevel?)null };
        var groups = _library.Grouped(level, NotPassedFilter.IsChecked == true);
        var rows = groups.SelectMany(group => group.Tasks.Select(task =>
        {
            var latest = task.Attempts.OrderByDescending(attempt => attempt.At).FirstOrDefault();
            var lastDate = latest?.At ?? task.CreatedAt;
            return new HistoryRow(task, $"{group.TopicName} › {task.Title} · {task.Level} · {task.Attempts.Count} attempts · best {PteTaskRules.Best(task)} · latest {PteTaskRules.Latest(task)} · {PteTaskRules.TrendText(task)} · {lastDate:g} · Tip {latest?.TipsOpened ?? 0}/3");
        })).ToList();
        TaskList.ItemsSource = rows;
        if (_selectedTaskId is Guid id) TaskList.SelectedItem = rows.FirstOrDefault(row => row.Task.Id == id);
    }

    private void RenderSelectedTask()
    {
        if (TaskList.SelectedItem is not HistoryRow row)
        {
            // Nothing selected (e.g. the situation was just deleted): show no stale details.
            DetailTitle.Text = string.Empty;
            DetailSituation.Text = string.Empty;
            RepeatedText.Text = string.Empty;
            RepeatedText.Visibility = Visibility.Collapsed;
            AttemptsList.ItemsSource = null;
            return;
        }
        _selectedTaskId = row.Task.Id;
        var task = row.Task;
        DetailTitle.Text = task.Title;
        DetailSituation.Text = task.Situation;
        RepeatedText.Text = PteWritingPresentation.RepeatedText(task);
        RepeatedText.Visibility = RepeatedText.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        AttemptsList.ItemsSource = PteWritingPresentation.AttemptRows(task);
    }

    private void WriteTab_Click(object sender, RoutedEventArgs e) => ShowWriteTab();
    private void HistoryTab_Click(object sender, RoutedEventArgs e) { StopTimer(); WritePanel.Visibility = Visibility.Collapsed; HistoryPanel.Visibility = Visibility.Visible; RenderHistory(); }
    private void ShowWriteTab() { HistoryPanel.Visibility = Visibility.Collapsed; WritePanel.Visibility = Visibility.Visible; }
    private async void NewSituation_Click(object sender, RoutedEventArgs e) => await NewSituationAsync();
    private void Tip_Click(object sender, RoutedEventArgs e) => _session?.RevealTip();
    private async void Check_Click(object sender, RoutedEventArgs e)
    {
        await CheckAsync();
    }
    private void Retry_Click(object sender, RoutedEventArgs e) { if (_session?.Task is { } task) { StopTimer(); ApplyLanguageSetting(); _renderedState = PteWritingState.Idle; _session.Retry(task.Id); } }
    private void RetrySelected_Click(object sender, RoutedEventArgs e)
    {
        if (TaskList.SelectedItem is not HistoryRow row || _session is null) return;
        ApplyLanguageSetting();
        _renderedState = PteWritingState.Idle; // Viết lại always starts with an empty box.
        _session.Retry(row.Task.Id);
        ShowWriteTab();
    }
    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (TaskList.SelectedItem is not HistoryRow row || _library is null) return;
        if (!_deleteArmed) { _deleteArmed = true; DeleteButton.Content = "Click again to delete"; return; }
        _deleteArmed = false; DeleteButton.Content = "Delete";
        var id = row.Task.Id;
        _selectedTaskId = null;
        // The Viết tab must not check (and fail to save) against a situation that no longer exists.
        if (_session?.Task?.Id == id) { StopTimer(); _session.Reset(); }
        _library.DeleteTask(id);
        // The list is rebuilt later (Library.Changed is dispatched), so clear the details now.
        TaskList.SelectedItem = null;
        RenderSelectedTask();
    }
    private void HistoryFilter_Changed(object sender, RoutedEventArgs e) { if (!_rendering) RenderHistory(); }
    private void TaskList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // A delete armed on one situation must not carry over to another.
        _deleteArmed = false;
        DeleteButton.Content = "Delete";
        RenderSelectedTask();
    }
    private void AnswerBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_rendering || _session is null) return;
        if (AnswerBox.Text.Length > 0 && TimerToggle.IsChecked == true)
        {
            _session.NoteTyping();
            if (!_timer.IsEnabled) StartTimer();
        }
        var count = PteTaskRules.CountWords(AnswerBox.Text);
        CounterText.Text = PteWritingPresentation.CounterText(count, _session.Task?.Level ?? CurrentLevel());
        CounterText.Foreground = (Brush)new BrushConverter().ConvertFromString(PteWritingPresentation.RangeColor(PteTaskRules.RangeState(count, _session.Task?.Level ?? CurrentLevel())))!;
    }
    private void TimerToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_session is null) return;
        _session.TimerOn = TimerToggle.IsChecked == true;
        if (_session.TimerOn && AnswerBox.Text.Length > 0) { _session.NoteTyping(); StartTimer(); }
        else StopTimer();
    }
    private void StartTimer() { if (_session is null || !_session.TimerOn || _session.Task is null) return; _timerStarted ??= DateTimeOffset.Now; _timer.Start(); Timer_Tick(this, EventArgs.Empty); }
    private void StopTimer() { _timer.Stop(); _timerStarted = null; TimerText.Text = string.Empty; }
    private void Timer_Tick(object? sender, EventArgs e)
    {
        if (_timerStarted is not { } started || _session?.Task is not { } task) return;
        var remaining = PteTaskRules.Format(task.Level).Minutes * 60 - (int)(DateTimeOffset.Now - started).TotalSeconds;
        TimerText.Text = PteWritingPresentation.TimerText(remaining);
    }
    private void Page_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is false) StopTimer();
        else if (!_disposed) PopulateTopics();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        StopTimer();
        _timer.Tick -= Timer_Tick;
        IsVisibleChanged -= Page_IsVisibleChanged;
        if (_session is not null) { _session.Changed -= Session_Changed; _session.Dispose(); }
        if (_library is not null) _library.Changed -= Library_Changed;
        if (_history is not null) _history.Changed -= History_Changed;
        AttemptChecked = null;
    }

    private sealed record HistoryRow(PteTask Task, string Label) { public override string ToString() => Label; }
}
