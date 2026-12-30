using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PteFloatingSentence.Core.Pte;
using PteFloatingSentence.Windows;
using PteFloatingSentence.Windows.Infrastructure;
using static PteFloatingSentence.Mac.SettingsUi;

namespace PteFloatingSentence.Mac;

/// <summary>Summarize Written Text: guided at your own pace, or timed with a clock that keeps running when you leave.</summary>
public sealed class SwtView : UserControl, IScrollsToTop
{
    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly DispatcherTimer _autosave = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly TextBlock _heading = Copy("", 20, Primary, true);
    private readonly StackPanel _picker = Column();
    private readonly TextBlock _details = Hint("");
    private readonly TextBlock _latest = Hint("");
    private readonly Button _guided, _timed, _last;
    private readonly StackPanel _workspace = Column();
    private readonly TextBlock _passageText = Copy("", 15);
    private readonly StackPanel _hints = Column();
    private readonly CheckBox _shorten = new() { Content = "Show key sentences only" };
    private readonly TextBlock _notes = Copy("", 13, Success);
    private readonly Button _import, _submit, _save;
    private readonly TextBlock _counter = Copy("", 14, Sky, true);
    private readonly TextBox _answer = new() { Name = "SwtAnswer", AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 90, MaxHeight = 170, FontSize = 14, VerticalContentAlignment = VerticalAlignment.Top };
    private readonly TextBlock _form = Copy("", 12, Warning);
    private readonly StackPanel _result = Column();
    private readonly TextBlock _reference = Copy("", 13, Success);
    private readonly Grid _comparison;
    private readonly TextBlock _before = Copy("");
    private readonly TextBlock _after = Copy("");
    private readonly TextBlock _disclosure = Hint("");
    private readonly CheckBox _optIn = new() { Content = "Try experimental AI feedback for this answer" };
    private readonly Button _analyze, _retry;
    private readonly TextBlock _analysis = Copy("", 13);
    private readonly TextBlock _notice = Copy("", 12, Warning);

    private TimeProvider _clock = TimeProvider.System;
    private Passage _passage = null!;
    private PteStore _store = null!;
    private AiSwtReviewer? _reviewer;
    private CancellationTokenSource? _request;
    private Attempt[] _history = [];
    private SwtSession? _session;
    private bool _loading;
    private bool _dirty;
    private string _combined = "";

    public event Action? BackRequested;
    public event Action<string>? UnseenRequested;
    public event Action? ScrollToTopRequested;
    public Func<string>? NativeLanguage { get; set; }

    public SwtView()
    {
        _guided = Command("", () => StartMode("guided"), "");
        _timed = Command("", () => StartMode("timed"), "");
        _last = Command("Last attempt", () => { if (LatestAttempt is { } last) Display(last); });
        _import = Command("Use Combine draft", () => _answer.Text = _combined);
        _submit = Command("Submit", Finish, "");
        _save = Command("Save draft", () => { _dirty = true; Flush(); });
        _analyze = Command("AI Review", () => _ = ReviewAsync(), "");
        _retry = Command("Retry", Retry);
        AutomationProperties.SetName(_answer, "Your summary");
        _passageText.LineHeight = 24;
        _reference.LineHeight = _analysis.LineHeight = 22;
        _before.VerticalAlignment = _after.VerticalAlignment = VerticalAlignment.Top;
        foreach (var block in new[] { _notes, _form, _latest, _analysis, _notice }) HideWhenEmpty(block);

        _picker.Children.Add(_details);
        _picker.Children.Add(Mode("Guided", "Use notes and Foundation work at your own pace.", _guided));
        _picker.Children.Add(Mode("Timed", "10 minutes, no hints. The clock continues if you leave. When time runs out your last draft is submitted automatically.", _timed));
        _picker.Children.Add(Flow(_last, _latest));

        _hints.Children.Add(_shorten);
        _hints.Children.Add(_notes);
        _hints.Children.Add(Left(_import));
        _comparison = Pair(_before, _after, "*,*");
        _result.Children.Add(_reference);
        _result.Children.Add(_comparison);
        _result.Children.Add(_disclosure);
        _result.Children.Add(_optIn);
        _result.Children.Add(Flow(_analyze, _retry, Command("Unseen passage", () => UnseenRequested?.Invoke(_passage.Topic))));
        _result.Children.Add(_analysis);
        foreach (var part in new Control[] { _passageText, _hints, _counter, _answer, _form, Flow(_submit, _save), _result })
            _workspace.Children.Add(part);
        var root = Column(Pair(Copy("SUMMARIZE WRITTEN TEXT", 12, Sky, true), Command("Back to passages", Leave)),
            _heading, Hint("Write one complete sentence of 5–75 words."), PanelCard(Column(_picker, _workspace, _notice)));
        Content = root;

        _tick.Tick += (_, _) => RefreshTime();
        _autosave.Tick += (_, _) => Flush();
        _shorten.IsCheckedChanged += (_, _) => Filter();
        _optIn.IsCheckedChanged += (_, _) => RefreshProvider();
        OnText(_answer, Edited);
    }

    private static Control Mode(string name, string description, Button start)
    {
        var text = Column(Copy(name, 14, Primary, true), Hint(description));
        text.Spacing = 3;
        return PanelCard(Pair(text, start));
    }

    private Attempt? Draft(string mode) => _history.Where(a => a.Mode == mode && a.SubmittedUtc == null).MaxBy(a => a.StartedUtc);
    private Attempt? LatestAttempt => _history.Where(a => a.Mode is "guided" or "timed" && a.SubmittedUtc != null).MaxBy(a => a.SubmittedUtc);

    public void Begin(Passage passage, PteStore store, AiSwtReviewer? reviewer, TimeProvider clock)
    {
        CancelReview();
        _session = null;
        _dirty = false;
        _store = store;
        _passage = passage;
        _reviewer = reviewer;
        _clock = clock;
        _heading.Text = passage.Title;
        _notice.Text = "";
        _picker.IsVisible = true;
        _workspace.IsVisible = false;
        LoadChoices();
        ScrollToTopRequested?.Invoke();
    }

    private bool Access(Action action)
    {
        try { action(); return true; }
        catch (Exception e) when (PteSkillsPage.IsStorageError(e))
        {
            _notice.Text = "Local storage unavailable. Check file permissions and retry.";
            return false;
        }
    }

    private void LoadChoices()
    {
        _guided.IsEnabled = _timed.IsEnabled = _last.IsEnabled = false;
        if (!Access(() => _history = _store.RecoverExpired(_clock)
            .Where(a => a.PassageId == _passage.Id && a.Revision == _passage.Revision).ToArray())) return;
        _notice.Text = string.Join(" ", _store.Warnings.Distinct());
        _details.Text = $"{_passage.Topic}   ·   {_passage.Level}   ·   {_passage.WordCount} words   ·   "
            + (_history.Length == 0 ? "Unseen" : "Previously opened");
        _guided.IsEnabled = _timed.IsEnabled = _last.IsEnabled = true;
        _guided.Content = Draft("guided") == null ? "Start Guided" : "Resume Guided";
        _timed.Content = Draft("timed") == null ? "Start Timed" : "Resume Timed";
        _latest.Text = LatestAttempt is { } last ? $"{last.Mode} · {last.SubmittedUtc?.ToLocalTime():g}" : "";
        _last.IsVisible = LatestAttempt != null;
    }

    private void StartMode(string mode, Attempt? parent = null)
    {
        var draft = Draft(mode) ?? new Attempt(Guid.NewGuid(), _passage.Id, _passage.Revision, mode,
            _clock.GetUtcNow(), null, "", [], "", parent?.Id, false);
        if (Access(() => _store.Save(draft))) Display(draft);
    }

    private void Display(Attempt attempt)
    {
        CancelReview();
        _loading = true;
        _session = new SwtSession(attempt, _clock);
        _dirty = false;
        var guided = attempt.Mode == "guided";
        var active = attempt.SubmittedUtc == null;
        _picker.IsVisible = false;
        _workspace.IsVisible = true;
        _hints.IsVisible = guided && active;
        _shorten.IsChecked = false;
        _passageText.Text = _passage.Text;
        _heading.Text = $"{_passage.Title}   ·   {(guided ? "Guided" : "Timed")}";
        _result.IsVisible = false;
        _reference.Text = _analysis.Text = _before.Text = _after.Text = _notes.Text = _notice.Text = _combined = "";
        if (guided && active)
        {
            var foundation = new FoundationSession(_passage, _history);
            _combined = foundation.BuildDraft();
            _notes.Text = string.Join("\n", _history.Where(a => a.Mode == "read").Select(a => a.Notes)
                .Append(foundation.Latest("notes")?.Notes).Where(n => !string.IsNullOrWhiteSpace(n)));
            _import.IsVisible = !string.IsNullOrWhiteSpace(_combined);
        }
        _answer.Text = attempt.Answer;
        _answer.IsReadOnly = !active;
        _submit.IsVisible = _save.IsVisible = active;
        _submit.Content = "Submit";
        _loading = false;
        ScrollToTopRequested?.Invoke();
        if (active) RefreshTime();
        else ShowResult();
    }

    private void Filter()
    {
        if (_session?.Current.Mode == "guided")
            _passageText.Text = _shorten.IsChecked == true
                ? string.Join(" ", _passage.Sentences.Where(s => s.Role != Role.Example).Select(s => s.Text))
                : _passage.Text;
    }

    private void Edited()
    {
        if (_loading || _session == null || _answer.IsReadOnly) return;
        if (!_session.Edit(_answer.Text ?? "")) { Finish(); return; }
        _dirty = true;
        _autosave.Stop();
        _autosave.Start();
        _notice.Text = "";
        UpdateForm();
    }

    private void UpdateForm()
    {
        if (_session == null) return;
        var attempt = _session.Current;
        var form = SwtForm.Check(attempt.Answer);
        var timed = attempt.Mode == "timed" && attempt.SubmittedUtc == null;
        var left = timed ? TimeSpan.FromSeconds(Math.Ceiling(_session.Remaining.TotalSeconds)) : TimeSpan.Zero;
        _counter.Text = (timed ? $"{(int)left.TotalMinutes:00}:{left.Seconds:00}   ·   " : "")
            + $"{form.Words} words" + (timed ? "" : $"   ·   {form.Sentences} sentence(s)");
        _form.Foreground = form.Valid && !form.NeedsReview ? Success : Warning;
        _form.Text = timed ? "" : string.Join("  ", new[]
        {
            form.Words is < 5 or > 75 ? "Use 5–75 words." : "",
            form.Sentences != 1 || !form.HasTerminal ? "Write one sentence with final punctuation." : "",
            form.NeedsReview ? "Check punctuation around abbreviations." : "",
            form.Valid ? "Form matches the local checks. Grammar is not assessed here." : ""
        }.Where(s => s.Length > 0));
        _import.IsEnabled = string.IsNullOrWhiteSpace(attempt.Answer);
    }

    private void RefreshTime()
    {
        if (_session == null || _session.Current.SubmittedUtc != null) return;
        if (_session.Expired) { Finish(); return; }
        if (_session.Current.Mode == "timed") _tick.Start();
        UpdateForm();
    }

    private bool Flush()
    {
        _autosave.Stop();
        if (_session == null || !_dirty) return true;
        if (!Access(() => _store.Save(_session.Current))) return false;
        _dirty = false;
        _notice.Text = "Saved on this device.";
        return true;
    }

    private void Finish()
    {
        if (_session == null) return;
        _tick.Stop();
        _autosave.Stop();
        var submitted = _session.Submit();
        _answer.IsReadOnly = true;
        _answer.Text = submitted.Answer;
        _dirty = true;
        if (!Flush())
        {
            _submit.Content = "Retry save";
            _save.IsVisible = false;
            return;
        }
        _submit.IsVisible = _save.IsVisible = _hints.IsVisible = false;
        _passageText.Text = _passage.Text;
        ShowResult();
        Dispatcher.UIThread.Post(_reference.BringIntoView, DispatcherPriority.Background);
    }

    private void ShowResult()
    {
        var attempt = _session!.Current;
        UpdateForm();
        _result.IsVisible = true;
        _notice.Text = "";
        _reference.Text = (attempt.TimedOut ? "Time expired. Your last draft was submitted.\n" : "")
            + "Sample summary\n" + _passage.ModelAnswer + "\n\nSource ideas\n"
            + string.Join("\n", _passage.Ideas.Select(i => $"{i.SentenceId}   {_passage.Sentences.First(s => s.Id == i.SentenceId).Text}"));
        var previous = _history.FirstOrDefault(x => x.Id == attempt.RetryOf);
        _comparison.IsVisible = previous != null;
        _before.Text = "Previous\n" + previous?.Answer;
        _after.Text = "Rewrite\n" + attempt.Answer;
        _retry.IsEnabled = !_history.Any(x => x.Id != attempt.Id && x.Mode == attempt.Mode && x.SubmittedUtc == null);
        _optIn.IsChecked = false;
        RefreshProvider();
        Access(() => { if (_store.ReadReview(attempt.Id) is { } saved) ShowReview(saved); });
    }

    private void RefreshProvider()
    {
        var ready = _reviewer?.Available == true;
        var answered = !string.IsNullOrWhiteSpace(_answer.Text);
        _optIn.IsVisible = ready && answered;
        _analyze.IsEnabled = _request == null && _optIn.IsChecked == true && ready && answered;
        _disclosure.Text = ready
            ? $"AI Review sends only the passage, source ideas and your answer to {_reviewer!.Provider}. Feedback is for practice."
            : "Compare with the sample offline. Configure a provider in Settings → AI for optional feedback.";
    }

    private void ShowReview(Review review)
    {
        var previous = _session!.Current.RetryOf is Guid id ? _store.ReadReview(id) : null;
        _analysis.Text = string.Join("\n\n", review.Ideas.Select(i =>
        {
            var before = previous?.Ideas.FirstOrDefault(x => x.IdeaId == i.IdeaId)?.Status;
            var change = before != null && before != i.Status ? $"{before} → " : "";
            var source = _passage.Ideas.FirstOrDefault(x => x.Id == i.IdeaId)?.SentenceId;
            return $"{source}  ·  {change}{i.Status}   {i.Evidence}\n{i.HintVi}";
        })) + "\n\nGrammar\n" + string.Join("\n", review.Grammar)
            + "\n\nVocabulary\n" + string.Join("\n", review.Vocabulary)
            + "\n\nSuggested rewrite\n" + review.Rewrite;
    }

    private async Task ReviewAsync()
    {
        if (!_analyze.IsEnabled || _reviewer == null || _session?.Current is not { SubmittedUtc: not null } submitted) return;
        using var request = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        _request = request;
        _analyze.IsEnabled = false;
        _notice.Text = "Reviewing…";
        try
        {
            var review = await _reviewer.ReviewAsync(_passage, submitted, request.Token, NativeLanguage?.Invoke() ?? "vi");
            if (_request != request || _session?.Current.Id != submitted.Id) return;
            _notice.Text = "";
            // Show a review the user may have paid for even when it cannot be saved.
            ShowReview(review);
            Access(() => _store.SaveReview(submitted.Id, review));
            _analysis.BringIntoView();
        }
        catch (Exception)
        {
            if (_request == request) _notice.Text = "Review unavailable. Your answer is saved. Try AI Review again.";
        }
        finally
        {
            if (_request == request) { _request = null; RefreshProvider(); }
        }
    }

    private void CancelReview()
    {
        var pending = _request;
        _request = null;
        pending?.Cancel();
        if (pending != null) _notice.Text = "";
    }

    private void Retry()
    {
        if (_session?.Current is not { SubmittedUtc: not null } previous) return;
        _history = [.. _history.Where(x => x.Id != previous.Id), previous];
        StartMode(previous.Mode, previous);
    }

    public void Suspend()
    {
        CancelReview();
        _tick.Stop();
        if (_session is { Expired: true, Current.SubmittedUtc: null }) Finish();
        else Flush();
    }

    public void Resume()
    {
        if (_session == null) LoadChoices();
        else if (_session.Current.SubmittedUtc != null) RefreshProvider();
        else RefreshTime();
    }

    private void Leave()
    {
        Suspend();
        if (_dirty) return;
        _session = null;
        BackRequested?.Invoke();
    }
}
