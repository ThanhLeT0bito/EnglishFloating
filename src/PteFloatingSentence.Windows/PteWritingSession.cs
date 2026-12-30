using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows;

/// <summary>The flow of one PTE Writing practice, from an empty page to a reviewed attempt.</summary>
public enum PteWritingState
{
    /// <summary>No situation yet.</summary>
    Idle,

    /// <summary>Asking the AI for a situation.</summary>
    Generating,

    /// <summary>A situation is shown; the learner is writing.</summary>
    Writing,

    /// <summary>The AI is reviewing the text.</summary>
    Reviewing,

    /// <summary>The review is shown.</summary>
    Reviewed,

    /// <summary>A generate or review failed; the typed text is kept so nothing is lost.</summary>
    Error
}

/// <summary>
/// UI-independent flow of one PTE Writing practice: ask the AI for a situation and save it, reveal tips in order, check
/// the learner's text (reviewed by AI, scored locally), save the attempt and record its mistakes once, then start the
/// same situation again or move on. A newer call cancels the older one and a stale result is ignored. The typed text is
/// never lost on error or cancel. Not thread-safe: call it from the UI thread.
/// </summary>
/// <remarks>
/// The session holds no event subscriptions of its own. It owns one <see cref="CancellationTokenSource"/> at a time,
/// cancelled and disposed when a new call starts and in <see cref="Dispose"/>; its only event, <see cref="Changed"/>,
/// is cleared in <see cref="Dispose"/> so a late result can raise nothing. A subscriber to <see cref="Changed"/> owns
/// its handler and must unsubscribe (-=) when it goes away.
/// </remarks>
public sealed class PteWritingSession : IDisposable
{
    public const string UnexpectedErrorMessage = "Something went wrong. Please try again.";

    private readonly IPteWritingCoach _coach;
    private readonly PteWritingLibrary _library;
    private readonly WritingHistoryBook? _history;
    private readonly Func<DateTimeOffset> _clock;

    private CancellationTokenSource? _request;
    private long _generation;
    private PteWritingState _resumeState = PteWritingState.Idle;
    private DateTimeOffset? _typingStartedAt;
    private bool _disposed;

    public PteWritingSession(
        IPteWritingCoach coach,
        PteWritingLibrary library,
        WritingHistoryBook? history,
        Func<DateTimeOffset>? clock = null)
    {
        _coach = coach ?? throw new ArgumentNullException(nameof(coach));
        _library = library ?? throw new ArgumentNullException(nameof(library));
        _history = history;
        _clock = clock ?? (() => DateTimeOffset.Now);
    }

    /// <summary>Raised after each state change. Subscribers own their handler and must unsubscribe when they go away.</summary>
    public event Action? Changed;

    /// <summary>Language of the situation's tips and the review explanations.</summary>
    public WritingExplanationLanguage Language { get; set; } = WritingExplanationLanguage.English;

    /// <summary>
    /// The learner's own language for the next request. A situation already shown keeps its translation and tips, and
    /// is reviewed in the language set when it is checked.
    /// </summary>
    public string NativeLanguage { get; set; } = MeaningLanguages.Vietnamese;

    /// <summary>
    /// Whether the countdown is running. When off, an attempt's seconds-spent is null. It never blocks checking.
    /// </summary>
    public bool TimerOn { get; set; }

    public PteWritingState State { get; private set; } = PteWritingState.Idle;

    /// <summary>The current situation, or null before the first one.</summary>
    public PteTask? Task { get; private set; }

    /// <summary>The latest review, or null before the text is checked.</summary>
    public PteReview? Review { get; private set; }

    /// <summary>The attempt saved by the latest successful check.</summary>
    public PteAttempt? LastAttempt { get; private set; }

    /// <summary>
    /// The newest saved attempt of the current situation. The page shows it in the folded "Bài trước" box only while
    /// writing (after Viết lại); after a check it is the attempt just reviewed.
    /// </summary>
    public PteAttempt? PreviousAttempt => Task is { Attempts.Count: > 0 } task ? task.Attempts[^1] : null;

    /// <summary>The last error message, or null.</summary>
    public string? Error { get; private set; }

    /// <summary>The text the learner last submitted, kept so the page can read it back after an error.</summary>
    public string? Text { get; private set; }

    /// <summary>How many tip tiers are open (0–3).</summary>
    public int TipsRevealed { get; private set; }

    /// <summary>How many tip tiers this situation has (at most 3).</summary>
    public int AvailableTips => Task is null ? 0 : WritingTipRules.AvailableTiers(Task.Tips).Count;

    /// <summary>True while a generate or review is in flight.</summary>
    public bool IsBusy => State is PteWritingState.Generating or PteWritingState.Reviewing;

    /// <summary>Asks the AI for a new situation about <paramref name="topic"/> at <paramref name="level"/> and saves it.</summary>
    public async Task NewSituationAsync(WritingTopic topic, WritingLevel level)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(topic);
        var (request, generation) = BeginRequest();
        Error = null;
        SetState(PteWritingState.Generating);

        try
        {
            var recent = _library.RecentTitles(topic.Key, level);
            var task = await _coach.GenerateAsync(new PteGenerateRequest(topic, level, Language, recent) { NativeLanguage = NativeLanguage }, request.Token);
            if (!IsCurrent(generation))
                return;

            _library.AddTask(task);
            Task = task;
            Review = null;
            LastAttempt = null;
            Text = null;
            TipsRevealed = 0;
            _typingStartedAt = null;
            SetStableState(PteWritingState.Writing);
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested)
        {
            // Superseded or cancelled; whoever cancelled has already restored the state.
        }
        catch (Exception error)
        {
            if (!IsCurrent(generation))
                return;

            Error = MessageFor(error);
            SetState(PteWritingState.Error);
        }
        finally
        {
            EndRequest(request);
        }
    }

    /// <summary>
    /// Reviews <paramref name="text"/>, scores it locally, saves the attempt under the situation and records its
    /// mistakes in the history once. A failed or cancelled review keeps the text and saves nothing.
    /// </summary>
    public async Task CheckAsync(string? text)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var task = Task;
        // A reviewed text is checked once (no second AI call or duplicate attempt); Viết lại starts the next attempt.
        if (task is null || IsBusy || State == PteWritingState.Reviewed)
            return;

        Text = text;
        var trimmed = (text ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            Error = AiPteWritingCoach.EmptyTextMessage;
            SetState(PteWritingState.Error);
            return;
        }

        var (request, generation) = BeginRequest();
        Error = null;
        SetState(PteWritingState.Reviewing);

        try
        {
            var review = await _coach.ReviewAsync(task, trimmed, Language, request.Token, NativeLanguage);
            if (!IsCurrent(generation))
                return;

            var words = PteTaskRules.CountWords(trimmed);
            var scores = PteTaskRules.WithForm(review.CriterionScores, trimmed, task.Level);
            var isFirstAttempt = task.Attempts.Count == 0;
            var attempt = new PteAttempt
            {
                At = _clock(),
                Text = trimmed,
                WordCount = words,
                SecondsSpent = ElapsedSeconds(),
                TipsOpened = TipsRevealed,
                OverallScore = PteTaskRules.OverallScore(scores, words, task.Level),
                CriterionScores = scores,
                Review = review
            };

            _library.AddAttempt(task.Id, attempt);
            _history?.RecordPteAttempt(task, attempt, isFirstAttempt);
            // Keep the cached situation in step with the library so the next first-attempt check is judged correctly.
            Task = _library.Find(task.Id) ?? task with { Attempts = task.Attempts.Append(attempt).ToList() };
            Review = review;
            LastAttempt = attempt;
            SetStableState(PteWritingState.Reviewed);
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested)
        {
            // Superseded or cancelled; the state has already been restored.
        }
        catch (Exception error)
        {
            if (!IsCurrent(generation))
                return;

            Error = MessageFor(error);
            SetState(PteWritingState.Error);
        }
        finally
        {
            EndRequest(request);
        }
    }

    /// <summary>
    /// Starts the situation <paramref name="taskId"/> again ("Viết lại"): keeps the saved situation and its previous
    /// attempts but clears the box, the tips and the timer. An unknown id does nothing.
    /// </summary>
    public void Retry(Guid taskId)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var task = _library.Find(taskId);
        if (task is null)
            return;

        // Drop any in-flight work: its late result must not land on the fresh attempt.
        ++_generation;
        _request?.Cancel();
        Task = task;
        Review = null;
        LastAttempt = null;
        Error = null;
        Text = null;
        TipsRevealed = 0;
        _typingStartedAt = null;
        SetStableState(PteWritingState.Writing);
    }

    /// <summary>
    /// Drops the current situation and returns to <see cref="PteWritingState.Idle"/>, e.g. after it was deleted, so
    /// nothing can be checked against it. In-flight work is cancelled and its late result ignored. The submitted
    /// <see cref="Text"/> is left alone, so the page keeps whatever is in the box.
    /// </summary>
    public void Reset()
    {
        if (_disposed)
            return;

        ++_generation;
        _request?.Cancel();
        Task = null;
        Review = null;
        LastAttempt = null;
        Error = null;
        TipsRevealed = 0;
        _typingStartedAt = null;
        SetStableState(PteWritingState.Idle);
    }

    /// <summary>Opens the next tip tier (key words, then grammar, then an opening line). Stops at the last tier.</summary>
    public bool RevealTip()
    {
        if (_disposed || Task is null || TipsRevealed >= AvailableTips)
            return false;

        TipsRevealed++;
        Changed?.Invoke();
        return true;
    }

    /// <summary>Marks when the box first received text, so the seconds spent are measured from there.</summary>
    public void NoteTyping()
    {
        if (_disposed)
            return;

        _typingStartedAt ??= _clock();
    }

    /// <summary>Stops an in-flight generate or review and returns to the previous stable state. Nothing is saved.</summary>
    public void Cancel()
    {
        if (_disposed || !IsBusy)
            return;

        ++_generation;
        _request?.Cancel();
        SetState(_resumeState);
    }

    private int? ElapsedSeconds()
    {
        if (!TimerOn || _typingStartedAt is not { } started)
            return null;

        return Math.Max(0, (int)(_clock() - started).TotalSeconds);
    }

    private (CancellationTokenSource Request, long Generation) BeginRequest()
    {
        if (IsStable(State))
            _resumeState = State;
        _request?.Cancel();
        _request?.Dispose();
        var request = new CancellationTokenSource();
        _request = request;
        return (request, ++_generation);
    }

    private void EndRequest(CancellationTokenSource request)
    {
        if (ReferenceEquals(_request, request))
            _request = null;
        request.Dispose();
    }

    private bool IsCurrent(long generation) => !_disposed && generation == _generation;

    private static bool IsStable(PteWritingState state) =>
        state is PteWritingState.Idle or PteWritingState.Writing or PteWritingState.Reviewed;

    private void SetStableState(PteWritingState state)
    {
        _resumeState = state;
        SetState(state);
    }

    private void SetState(PteWritingState state)
    {
        State = state;
        Changed?.Invoke();
    }

    // Only InvalidOperationException messages from the coach are safe and useful to show; all other errors stay generic.
    private static string MessageFor(Exception error) =>
        error is InvalidOperationException && !string.IsNullOrWhiteSpace(error.Message) ? error.Message : UnexpectedErrorMessage;

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        ++_generation;
        _request?.Cancel();
        _request?.Dispose();
        _request = null;
        Changed = null;
    }
}
