using System.IO;
using System.Text.RegularExpressions;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows;

internal sealed record DailyScreen(string Title, string Body, string[] Commands,
    string? Input = null, WritingMistakeGroup? Group = null, VoicePanel? Voice = null);

/// <summary>Shared interaction logic. Native controls own input, focus and the embedded trainer.</summary>
internal sealed class DailyPlanPresenter(DailySessionController run, ISentenceAudioPlayback? audio, Action<DailyScreen> render)
{
    private EnglishReflexRound? _reflex;
    private ShadowingVoice? _voice;
    private ShadowingReview? _review;

    public void AttachVoice(ShadowingVoice voice)
    {
        _voice = voice;
        voice.Changed += () =>
        {
            if (_reflex is { IsShadowing: true }) RenderReflex(_review?.Drill(audio != null) ?? _reflex.Compare(audio != null));
        };
    }

    private void RenderReflex(DailyScreen screen)
    {
        if (_reflex is { IsShadowing: true } round && _voice != null)
        {
            if (_review == null && round.ShowWords)
                screen = screen with { Commands = [.. screen.Commands, "Score history"] };
            var panel = _voice.Panel(round.ShowWords);
            screen = screen with { Voice = panel, Commands = panel.Modal ? [] : screen.Commands };
        }
        render(screen);
    }

    public Task VoiceCommandAsync(string command, string resource, string key)
    {
        if (_reflex is not { IsShadowing: true } round || _voice == null) return Task.CompletedTask;
        StopAudio();
        return _voice.HandleAsync(command, _review?.Word ?? round.Model, resource, key);
    }

    public string InputCommand => _reflex is null ? "Check" : "Compare";
    private int _minutes = 5;
    private bool _active, _busy, _hinted, _ownsAudio;
    private DailyResult? _checked;
    private int _generation;
    private Func<Task>? _retry;
    private string _answer = "";
    private DailySession Session => run.Session!;
    private DailyItem Item => Session.Current!;
    private string Progress => $"{Session.Cursor + 1} of {Session.Items.Count}";

    public void Open() => Execute(async () =>
    {
        await run.RecoverAsync();
        Home();
    });

    public void Leave()
    {
        _generation++;
        _active = false;
        ResetItem();
    }

    private void StopAudio()
    {
        _generation++;
        if (_ownsAudio) audio?.Stop();
        _ownsAudio = false;
    }

    private void ResetItem()
    {
        StopAudio();
        _voice?.Reset();
        _reflex = null;
        _review = null;
        _answer = "";
        _checked = null;
        _hinted = false;
    }

    private async void Execute(Func<Task> action)
    {
        if (_busy) return;
        _busy = true;
        _retry = action;
        try { await action(); _retry = null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            render(new("Progress could not be saved or loaded", "Check disk space and file permissions. Your last saved session is kept.", ["Retry save"]));
        }
        finally { _busy = false; }
    }

    public void Completed(TrainerReview review) => Execute(() =>
    {
        run.FinishCorrection(review);
        ShowItem();
        return Task.CompletedTask;
    });

    private void Home()
    {
        _active = false;
        ResetItem();
        if (run.Session is { Current: not null } saved)
        {
            var choices = saved.Day == run.Today ? new[] { "Resume" } : new[] { "Resume yesterday", "Start today" };
            if (saved.Day != run.Today.AddDays(-1) && choices.Length > 1) choices[0] = "Resume previous";
            render(new($"Paused · {saved.Minutes} min", $"{saved.Day:d}   ·   {saved.Cursor} of {saved.Items.Count} finished.\n" +
                "Resume at the current task. Unsubmitted text is not saved." +
                (choices.Length > 1 ? " Starting today replaces this session." : ""), [.. choices, "English Reflex"]));
        }
        else if (run.Session is { Current: null } done && done.Day == run.Today) Summary();
        else Setup();
    }

    private void Setup()
    {
        var plan = run.Preview(_minutes);
        int Count(DailyKind kind) => plan.Items.Count(i => i.Kind == kind);
        var description = Count(DailyKind.Sample) == 1
            ? "No tasks due. Try one sample, or add a sentence in Sentences."
            : $"Cards   {Count(DailyKind.Card)}     /     Corrections   {Count(DailyKind.Mistake)}     /     Listening   {Count(DailyKind.Dictation)}";
        var recovery = run.RecoveredInvalidFile ? "An unreadable session was backed up.\n" : "";
        render(new($"Today's practice · {_minutes} min", recovery + description +
            "\n\nTime is an estimate. Only available tasks are included. Progress saves after each task.",
            ["5 min", "10 min", "20 min", "30 min", "Start", "English Reflex"]));
    }

    private void Summary()
    {
        _active = false;
        var results = Session.Results;
        int Count(params DailyResult[] outcomes) => results.Count(outcomes.Contains);
        var keys = Session.Items.Where(i => i.Kind == DailyKind.Card).Select(i => i.SourceKey).ToHashSet();
        int tomorrow = run.Settings.FlashcardProgress.Count(p => keys.Contains(p.CardKey) && !p.IsMarkedDone &&
            p.Schedule?.Due == run.Today.AddDays(1));
        render(new("Summary", $"{Session.Day:d}   ·   {results.Count - Count(DailyResult.Skipped)} tasks completed\n\n" +
            $"Cards rated   {Count(DailyResult.Again, DailyResult.Hard, DailyResult.Remembered)}   ·   Due tomorrow   {tomorrow}\n" +
            $"Corrections   {Count(DailyResult.Correction, DailyResult.Transfer, DailyResult.SelfCheck)}   ·   New sentences correct   {Count(DailyResult.Transfer)}   ·   Self-checked   {Count(DailyResult.SelfCheck)}\n" +
            $"Listening   {Count(DailyResult.Listening)} correct without hints   ·   With hints   {Count(DailyResult.WithHints)}   ·   Try again   {Count(DailyResult.RetryListening)}\n" +
            $"Skipped   {Count(DailyResult.Skipped)}", ["New session", "English Reflex"]));
    }

    private void ShowItem()
    {
        ResetItem();
        if (!_active) { Home(); return; }
        // Previous answers have committed. A failed cleanup must only retry the remaining items.
        _retry = () => { ShowItem(); return Task.CompletedTask; };
        run.SkipMissing();
        if (Session.Current is null) { Summary(); return; }
        switch (Item.Kind)
        {
            case DailyKind.Card:
                render(new($"Smart Flashcards   ·   {Progress}", run.Card!.Phrase, ["Show answer", "Skip", "Pause"]));
                break;
            case DailyKind.Mistake:
                render(new($"My Mistakes Trainer   ·   {Progress}", "", ["Skip", "Pause"], Group: run.Group));
                break;
            case DailyKind.Dictation:
                _hinted = Session.AnswerSeen;
                Dictation();
                break;
            case DailyKind.Sample:
                render(new($"Sample   ·   {Progress}", TransferExamples.PastSimple.Prompt, ["Check", "Skip", "Pause"], ""));
                break;
        }
    }

    private void Dictation(string? error = null)
    {
        var text = _hinted ? Regex.Replace(run.Sentence!, @"(?<=\p{L})\p{L}", "_") : "Listen and type the sentence.";
        render(new($"Listening   ·   {Progress}", error + text,
            audio is null ? ["Text hints", "Check", "Skip", "Pause"] : ["Listen", "Text hints", "Check", "Skip", "Pause"], _answer));
    }

    public void Choose(string command, string answer)
    {
        if (command == "Retry save" && _retry != null) Execute(_retry);
        else Execute(() => HandleAsync(command, answer));
    }

    private async Task PlayAsync(string sentence, double? speed = null)
    {
        // Audio can load over the network. Keep Pause, Skip and Check responsive.
        if (audio == null) return;
        int generation = ++_generation;
        _ownsAudio = true;
        await audio.ToggleAsync(sentence, run.Settings.TtsVoice, speed ?? run.Settings.TtsSpeed);
        if (generation == _generation && audio.State.Error is not null)
        {
            if (_review?.Word != null) RenderReflex(_review.Drill(true, true));
            else if (_reflex != null) RenderReflex(_reflex.Compare(audio != null, "Audio unavailable. Read the model aloud."));
            else Dictation("Audio unavailable. Try Text hints.\n");
        }
    }

    private async Task HandleAsync(string command, string answer)
    {
        if (command == "English Reflex")
        {
            _reflex = new EnglishReflexRound(run.Today);
            render(_reflex.Prompt());
            return;
        }
        if (_reflex != null)
        {
            StopAudio();
            if (command is "Listen" or "Slow 0.8×")
            {
                _ = PlayAsync(_review?.Word ?? _reflex.Model, command == "Slow 0.8×" ? 0.8 : null);
                return;
            }
            if (_reflex is { IsShadowing: true, ShowWords: true } && _voice != null &&
                (command == "Score history" || _review != null))
            {
                _review ??= new ShadowingReview(_voice.History);
                if (_review.Word != null) _voice.Reset();
                if (command == "Back to Shadowing")
                {
                    _review = null;
                    RenderReflex(_reflex.Compare(audio != null));
                }
                else
                {
                    var page = _review.Choose(command, audio != null);
                    if (_review.Word == null) render(page);
                    else
                    {
                        _voice.Reset();
                        RenderReflex(page);
                    }
                }
                return;
            }
            if (_reflex.IsShadowing && command is not ("Hide text" or "Show text")) _voice?.Reset();
            if (command == "Back to Daily Plan") Home();
            else RenderReflex(_reflex.Choose(command, answer, audio != null));
            return;
        }
        _answer = answer;
        if (command.EndsWith(" min", StringComparison.Ordinal) && int.TryParse(command.Split(' ')[0], out var minutes))
        {
            _minutes = minutes;
            Setup();
            return;
        }
        switch (command)
        {
            case "New session": case "Start today": Setup(); return;
            case "Start":
                run.Start(_minutes);
                goto case "Resume";
            case "Resume": case "Resume yesterday": case "Resume previous":
                _active = true;
                ShowItem();
                return;
            case "Pause": Home(); return;
            case "Skip": run.Advance(DailyResult.Skipped); break;
            case "Show answer":
                if (run.Card is not { } card) break;
                render(new($"Smart Flashcards   ·   {Progress}", $"{card.Phrase}\n{card.Meaning}\n{card.Example}\n\nAgain repeats once at the end. Hard is due tomorrow.",
                    ["Again", "Hard", "Remembered", "Skip", "Pause"]));
                return;
            case "Again": case "Hard": case "Remembered":
                await run.RateAsync(Enum.Parse<FlashcardRating>(command));
                break;
            case "Text hints": run.MarkAnswerSeen(); _hinted = true; Dictation(); return;
            case "Listen":
                if (audio is null || run.Sentence is not { } sentence) break;
                _ = PlayAsync(sentence);
                return;
            case "Check":
                if (string.IsNullOrWhiteSpace(answer)) return;
                StopAudio();
                var sample = Item.Kind == DailyKind.Sample;
                var expected = sample ? TransferExamples.PastSimple.Answer : run.Sentence;
                if (expected is null) break;
                run.MarkAnswerSeen();
                var score = WritingTextMatch.ScoreDictation(expected, answer);
                int extra = score.Words.Count(w => w.Status == DictationWordStatus.Extra);
                bool correct = score.Total > 0 && score.Correct == score.Total && extra == 0;
                _checked = sample ? DailyResult.Sample : _hinted ? DailyResult.WithHints :
                    correct ? DailyResult.Listening : DailyResult.RetryListening;
                render(new(correct ? "Correct" : "Compare your answer",
                    $"Your answer   {answer}\nAnswer   {expected}\n{score.Correct} of {score.Total} words correct" +
                    (extra > 0 ? $"   ·   Extra words   {extra}" : ""), ["Next"]));
                return;
            case "Next" when _checked is { } result: run.Advance(result); break;
            default: return;
        }
        ShowItem();
    }
}
