using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows;

/// <summary>Runs the notebook queue or one externally selected Daily Plan item.</summary>
internal sealed class MistakeTrainerSession
{
    private readonly WritingHistoryBook _history;
    private readonly Queue<WritingMistakeGroup> _queue;
    private readonly Action<TrainerReview>? _saved;
    private readonly IWritingCoach? _coach;
    private readonly WritingExplanationLanguage _language;
    private readonly HashSet<TransferExamples> _seen = [];
    private readonly bool _allowExample;
    private readonly Action? _answerSeen;
    private Guid _id;
    private WritingMistake? _mistake;
    private WritingSession? _generation;
    private bool _saveFailed;
    private bool _generated;
    private string _message = "";

    public MistakeTrainer? Current { get; private set; }
    public bool Standalone => _saved is null;
    public bool Busy => _generation != null;
    public string Prompt => Current?.Prompt ?? "No mistakes to practise";
    public string Feedback => _message.Length > 0 ? _message : Current?.Feedback ?? "";
    public string ActionLabel => _saveFailed ? "Retry save" : Current?.ActionLabel ?? "";
    public string? GenerateLabel { get; }

    public MistakeTrainerSession(WritingHistoryBook history, IWritingCoach? coach, AppSettings? settings,
        WritingMistakeGroup? group = null, Guid attemptId = default, Action<TrainerReview>? saved = null, bool allowExample = true, Action? answerSeen = null)
    {
        _history = history;
        _coach = coach;
        _saved = saved;
        _language = settings?.WritingExplanationLanguage ?? WritingExplanationLanguage.English;
        _allowExample = allowExample;
        _answerSeen = answerSeen;
        _queue = group is null
            ? new(MistakeTrainer.Select(history.Current, WritingHistoryRules.DayOf(history.Now), WritingHistoryRules.MaxMistakes))
            : new([group]);
        if (coach is AiWritingCoach ai)
        {
            if (ai.GenerationRoute is (true, var provider)) GenerateLabel = $"Generate with {provider}";
        }
        else if (coach != null) GenerateLabel = $"Generate with {settings?.AiProvider.ToString() ?? "AI"}";
        Skip();
        if (group != null) _id = attemptId;
    }

    public void Skip()
    {
        Cancel();
        _generated = _saveFailed = false;
        _message = "";
        _id = Guid.NewGuid();
        _mistake = _queue.TryDequeue(out var group) ? group.Latest : null;
        if (_mistake == null)
        {
            Current = null;
            if (_history.Current.Mistakes.Any(m => !MistakeTrainer.IsUsable(m)))
                _message = "Skipped incomplete sentences or corrections and formatting-only changes.";
            return;
        }
        var example = TransferExamples.For(_mistake);
        Current = new(_mistake, _allowExample && (example == null || _seen.Add(example)));
    }

    public void Advance(string answer, bool reveal = false)
    {
        if (Busy || Current == null || _mistake == null) return;
        _message = "";
        if (!Current.Reviewing)
        {
            if (Current.Transferring && (reveal || !string.IsNullOrWhiteSpace(answer)))
            {
                try { _answerSeen?.Invoke(); }
                catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
                {
                    _message = "Unable to save progress. Check disk space and try again.";
                    return;
                }
            }
            if (reveal) Current.Reveal();
            else if (string.IsNullOrWhiteSpace(answer)) _message = "Type an answer first.";
            else Current.Submit(answer);
            return;
        }
        if (!Current.Transferring)
        {
            Current.StartTransfer();
            return;
        }
        var review = _history.TryRecordTrainer(_id, MistakeTrainer.Key(_mistake), Current.Outcome);
        if (review == null)
        {
            _saveFailed = true;
            _message = "Could not save. Retry or skip if the mistake was removed.";
            return;
        }
        if (_saved == null) Skip();
        else
        {
            Current = null;
            _saved(review);
        }
    }

    public bool CanGenerate => GenerateLabel != null && !_generated && Current is { Transferring: true, Reviewing: false }
        && _mistake != null && WritingSkillTags.IsTargetable(_mistake.Tag);

    public async Task<bool> GenerateAsync()
    {
        if (Busy || !CanGenerate || _coach == null || _mistake == null || Current == null) return false;
        using var session = new WritingSession(_coach);
        _generation = session;
        await session.GenerateAsync([], WritingLevel.Easy, _language, focusTags: [_mistake.Tag]);
        if (_generation != session) return false;
        _generation = null;
        if (session.Prompt == null)
        {
            _message = "Generation unavailable. Continue offline with your answer.";
            return false;
        }
        _generated = true;
        _message = "";
        Current.StartTransfer(session.Prompt);
        return true;
    }

    public void Cancel()
    {
        var previous = _generation;
        _generation = null;
        previous?.Cancel();
    }
}
