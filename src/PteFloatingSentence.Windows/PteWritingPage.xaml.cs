using System.Windows;
using System.Windows.Controls;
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
        _session.Language = draft.Settings.WritingExplanationLanguage;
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
        await _session.CheckAsync(AnswerBox.Text);
        if (_session.LastAttempt is { } attempt && _session.State == PteWritingState.Reviewed) AttemptChecked?.Invoke(attempt);
    }

    public async Task NewSituationAsync()
    {
        StopTimer();
        if (_draft is null || _session is null) return;
        _session.Language = _draft.Settings.WritingExplanationLanguage;
        if (TopicPicker.SelectedItem is not WritingTopic topic) return;
        await _session.NewSituationAsync(topic, CurrentLevel());
    }

    private void PopulateTopics()
    {
        if (_draft is null) return;
        TopicPicker.ItemsSource = WritingTopicRules.AllTopics(_draft.Settings);
        TopicPicker.DisplayMemberPath = nameof(WritingTopic.Name);
        TopicPicker.SelectedValuePath = null;
        TopicPicker.SelectedItem = TopicPicker.Items.OfType<WritingTopic>().FirstOrDefault();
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
        TranslationExpander.Visibility = task is { VietnameseTranslation.Length: > 0 } ? Visibility.Visible : Visibility.Collapsed;
        PointsList.ItemsSource = task?.Points.Select((point, i) => $"{i + 1}. {point}").ToList() ?? [];
        TipButton.Content = PteWritingPresentation.TipButtonText(_session.TipsRevealed, _session.AvailableTips);
        TipButton.IsEnabled = task is not null && _session.TipsRevealed < _session.AvailableTips;
        TipsList.ItemsSource = task is null ? [] : RevealedTips(task.Tips, _session.TipsRevealed);
        PreviousAttemptBox.Visibility = _session.PreviousAttempt is { } previous ? Visibility.Visible : Visibility.Collapsed;
        PreviousAttemptText.Text = _session.PreviousAttempt is { } old ? $"{old.At:g} · {old.WordCount} words · {old.OverallScore}/100\n{old.Text}" : string.Empty;
        // The session only holds submitted text, so copy it into the box when there is some (after a check or an
        // error) or when a fresh attempt starts (new situation or Viết lại). A tip or timer change while writing
        // must not wipe what the learner is typing.
        var freshAttempt = _session.State == PteWritingState.Writing && _renderedState != PteWritingState.Writing;
        _renderedState = _session.State;
        if ((_session.Text is not null || freshAttempt) && AnswerBox.Text != (_session.Text ?? string.Empty))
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
        ReviewPanel.Visibility = _session.Review is null ? Visibility.Collapsed : Visibility.Visible;
        if (_session.Review is { } review)
            RenderReview(task!, review, _session.LastAttempt);
        if (_session.State != PteWritingState.Writing) StopTimer();
    }

    private static IReadOnlyList<string> RevealedTips(WritingTips tips, int count)
    {
        var rows = new List<string>();
        if (count > 0) rows.Add("Vocabulary: " + string.Join(", ", tips.Vocabulary.Select(item => $"{item.English} — {item.Vietnamese}")));
        if (count > 1) rows.Add("Guide: " + tips.Grammar);
        if (count > 2) rows.Add("Starter: " + tips.Starter);
        return rows;
    }

    private void RenderReview(PteTask task, PteReview review, PteAttempt? attempt)
    {
        if (attempt is null) return;
        ScoreText.Text = $"Score {attempt.OverallScore}/100 · {review.OverallComment}";
        var format = PteTaskRules.Format(task.Level);
        var capped = task.Level != WritingLevel.Easy && (attempt.WordCount < format.FormMinWords || attempt.WordCount > format.FormMaxWords);
        if (capped) ScoreText.Text += $"\nScore capped at 50: write {format.FormMinWords}–{format.FormMaxWords} words";
        CriteriaList.ItemsSource = format.Criteria.Select(item =>
        {
            var score = review.CriterionScores.FirstOrDefault(x => x.Criterion == item.Criterion);
            return $"{PteWritingPresentation.CriterionLabel(item.Criterion)}: {(review.NotReviewed.Contains(item.Criterion) ? "not reviewed" : score?.Score.ToString() ?? "not reviewed")}";
        }).ToList();
        TenseList.ItemsSource = review.TenseParts.Select(PteWritingPresentation.TensePartLine).ToList();
        SentenceList.ItemsSource = review.SentenceReviews.Select(sentence => $"{sentence.Sentence}\n→ {sentence.Corrected}" + (sentence.Issues.Count == 0 ? string.Empty : "\n" + string.Join("; ", sentence.Issues.Select(issue => issue.Explanation)))).ToList();
        ModelAnswerText.Text = review.ModelAnswer;
    }

    private void RenderHistory()
    {
        if (_library is null) return;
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
        if (TaskList.SelectedItem is not HistoryRow row) return;
        _selectedTaskId = row.Task.Id;
        var task = row.Task;
        DetailTitle.Text = task.Title;
        DetailSituation.Text = task.Situation;
        var repeated = PteTaskRules.RepeatedMistakes(task).Select(key => GrammarTopics.Find(key)?.Name ?? key);
        RepeatedText.Text = "Lặp lại: " + string.Join(", ", repeated);
        AttemptsList.ItemsSource = task.Attempts.OrderByDescending(attempt => attempt.At).Select((attempt, i) => new AttemptRow($"Attempt {i + 1} · {attempt.At:g} · {attempt.WordCount} words · {attempt.OverallScore}/100", attempt.Text)).ToList();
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
    private void Retry_Click(object sender, RoutedEventArgs e) { if (_session?.Task is { } task) { StopTimer(); _renderedState = PteWritingState.Idle; _session.Retry(task.Id); } }
    private void RetrySelected_Click(object sender, RoutedEventArgs e)
    {
        if (TaskList.SelectedItem is not HistoryRow row || _session is null) return;
        _renderedState = PteWritingState.Idle; // Viết lại always starts with an empty box.
        _session.Retry(row.Task.Id);
        ShowWriteTab();
    }
    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (TaskList.SelectedItem is not HistoryRow row || _library is null) return;
        if (!_deleteArmed) { _deleteArmed = true; DeleteButton.Content = "Click again to delete"; return; }
        _deleteArmed = false; DeleteButton.Content = "Delete"; _library.DeleteTask(row.Task.Id); _selectedTaskId = null;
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
    private void Page_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e) { if (e.NewValue is false) StopTimer(); }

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
    private sealed record AttemptRow(string Label, string Text);
}
