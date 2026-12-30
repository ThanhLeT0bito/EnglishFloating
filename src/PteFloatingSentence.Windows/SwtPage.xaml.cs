using System.IO;
using System.Windows;
using System.Windows.Threading;
using PteFloatingSentence.Core.Pte;
using PteFloatingSentence.Windows.Infrastructure;
using UserControl = System.Windows.Controls.UserControl;

namespace PteFloatingSentence.Windows;

public partial class SwtPage : UserControl
{
    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly DispatcherTimer _save = new() { Interval = TimeSpan.FromMilliseconds(500) };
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
    public Func<string>? NativeLanguage { get; set; }

    public SwtPage()
    {
        InitializeComponent();
        _tick.Tick += (_, _) => RefreshTime();
        _save.Tick += (_, _) => Flush();
        Unloaded += (_, _) => Suspend();
    }

    private static Visibility Show(bool value) => value ? Visibility.Visible : Visibility.Collapsed;
    private Attempt? Draft(string mode) => _history.Where(a => a.Mode == mode && a.SubmittedUtc == null)
        .MaxBy(a => a.StartedUtc);
    private Attempt? LatestAttempt => _history.Where(a => a.Mode is "guided" or "timed" && a.SubmittedUtc != null)
        .MaxBy(a => a.SubmittedUtc);

    public void Begin(Passage passage, PteStore store, AiSwtReviewer? reviewer, TimeProvider clock)
    {
        CancelReview();
        _session = null;
        _store = store;
        _passage = passage;
        _reviewer = reviewer;
        _clock = clock;
        Heading.Text = passage.Title;
        Notice.Text = PassageText.Text = Reference.Text = Analysis.Text = Notes.Text = "";
        Picker.Visibility = Visibility.Visible;
        Workspace.Visibility = Visibility.Collapsed;
        LoadChoices();
        Heading.BringIntoView();
    }

    private bool Access(Action action)
    {
        try { action(); return true; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidDataException)
        {
            Notice.Text = "Local storage unavailable. Check file permissions and retry.";
            return false;
        }
    }

    private void LoadChoices()
    {
        Guided.IsEnabled = Timed.IsEnabled = Last.IsEnabled = false;
        if (!Access(() => _history = _store.RecoverExpired(_clock)
            .Where(a => a.PassageId == _passage.Id && a.Revision == _passage.Revision).ToArray())) return;
        Notice.Text = string.Join(" ", _store.Warnings.Distinct());
        Details.Text = $"{_passage.Topic}  /  {_passage.Level}  /  {_passage.WordCount} words  /  " +
            (_history.Length == 0 ? "Unseen" : "Previously opened");
        Guided.IsEnabled = Timed.IsEnabled = Last.IsEnabled = true;
        Guided.Content = Draft("guided") == null ? "Start Guided" : "Resume Guided";
        Timed.Content = Draft("timed") == null ? "Start Timed" : "Resume Timed";
        Latest.Text = LatestAttempt == null ? "" : $"{LatestAttempt.Mode} · {LatestAttempt.SubmittedUtc?.ToLocalTime():g}";
        Last.Visibility = Show(LatestAttempt != null);
    }

    private void Start(object sender, RoutedEventArgs e) => StartMode(sender == Timed ? "timed" : "guided");

    private void StartMode(string mode, Attempt? parent = null)
    {
        var draft = Draft(mode) ?? new Attempt(Guid.NewGuid(), _passage.Id, _passage.Revision, mode,
            _clock.GetUtcNow(), null, "", [], "", parent?.Id, false);
        if (Access(() => _store.Save(draft))) Display(draft);
    }

    private void ViewLast(object sender, RoutedEventArgs e)
    {
        if (LatestAttempt is { } last) Display(last);
    }

    private void Display(Attempt attempt)
    {
        CancelReview();
        _loading = true;
        _session = new SwtSession(attempt, _clock);
        _dirty = false;
        var guided = attempt.Mode == "guided";
        var active = attempt.SubmittedUtc == null;
        Picker.Visibility = Visibility.Collapsed;
        Workspace.Visibility = Visibility.Visible;
        Hints.Visibility = Show(guided && active);
        Shorten.IsChecked = false;
        PassageText.Text = _passage.Text;
        Heading.Text = $"{_passage.Title}   /   {(guided ? "Guided" : "Timed")}";
        Result.Visibility = Visibility.Collapsed;
        Reference.Text = Analysis.Text = Before.Text = After.Text = Notes.Text = Notice.Text = "";
        _combined = "";
        if (guided && active)
        {
            var foundation = new FoundationSession(_passage, _history);
            _combined = foundation.BuildDraft();
            Notes.Text = string.Join("\n", _history.Where(a => a.Mode == "read").Select(a => a.Notes)
                .Append(foundation.Latest("notes")?.Notes).Where(n => !string.IsNullOrWhiteSpace(n)));
            Import.Visibility = Show(!string.IsNullOrWhiteSpace(_combined));
        }
        Answer.Text = attempt.Answer;
        Answer.IsReadOnly = !active;
        SubmitButton.Visibility = Save.Visibility = Show(active);
        SubmitButton.Content = "Submit";
        _loading = false;
        Heading.BringIntoView();
        if (active) RefreshTime();
        else ShowResult();
    }

    private void Filter(object sender, RoutedEventArgs e)
    {
        if (_session?.Current.Mode == "guided")
            PassageText.Text = Shorten.IsChecked == true
                ? string.Join(" ", _passage.Sentences.Where(s => s.Role != Role.Example).Select(s => s.Text))
                : _passage.Text;
    }

    private void UseDraft(object sender, RoutedEventArgs e) => Answer.Text = _combined;

    private void Edited(object sender, RoutedEventArgs e)
    {
        if (_loading || _session == null || Answer.IsReadOnly) return;
        if (!_session.Edit(Answer.Text)) { Finish(); return; }
        _dirty = true;
        _save.Stop();
        _save.Start();
        Notice.Text = "";
        UpdateForm();
    }

    private void UpdateForm()
    {
        if (_session == null) return;
        var a = _session.Current;
        var f = SwtForm.Check(a.Answer);
        var timed = a.Mode == "timed" && a.SubmittedUtc == null;
        var remaining = timed ? TimeSpan.FromSeconds(Math.Ceiling(_session.Remaining.TotalSeconds)) : TimeSpan.Zero;
        Counter.Text = (timed ? $"{(int)remaining.TotalMinutes:00}:{remaining.Seconds:00}   ·   " : "")
            + $"{f.Words} words" + (timed ? "" : $"   ·   {f.Sentences} sentence(s)");
        Form.Text = timed ? "" : string.Join("  ", new[]
        {
            f.Words is < 5 or > 75 ? "Use 5–75 words." : "",
            f.Sentences != 1 || !f.HasTerminal ? "Write one sentence with final punctuation." : "",
            f.NeedsReview ? "Check punctuation around abbreviations." : "",
            f.Valid ? "Form matches the local checks. Grammar is not assessed here." : ""
        }.Where(s => s.Length > 0));
        Import.IsEnabled = string.IsNullOrWhiteSpace(a.Answer);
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
        _save.Stop();
        if (_session == null || !_dirty) return true;
        if (!Access(() => _store.Save(_session.Current))) return false;
        _dirty = false;
        Notice.Text = "Saved on this device.";
        return true;
    }

    private void SaveNow(object sender, RoutedEventArgs e)
    {
        _dirty = true;
        Flush();
    }

    private void Submit(object sender, RoutedEventArgs e) => Finish();

    private void Finish()
    {
        if (_session == null) return;
        _tick.Stop();
        _save.Stop();
        var submitted = _session.Submit();
        Answer.IsReadOnly = true;
        Answer.Text = submitted.Answer;
        _dirty = true;
        if (!Flush())
        {
            SubmitButton.Content = "Retry save";
            Save.Visibility = Visibility.Collapsed;
            return;
        }
        SubmitButton.Visibility = Save.Visibility = Hints.Visibility = Visibility.Collapsed;
        PassageText.Text = _passage.Text;
        ShowResult();
    }

    private void ShowResult()
    {
        var a = _session!.Current;
        UpdateForm();
        Result.Visibility = Visibility.Visible;
        Notice.Text = "";
        Reference.Text = (a.TimedOut ? "Time expired. Your last draft was submitted.\n" : "")
            + "Sample summary\n" + _passage.ModelAnswer + "\n\nSource ideas\n"
            + string.Join("\n", _passage.Ideas.Select(i => $"{i.SentenceId}   {_passage.Sentences.First(s => s.Id == i.SentenceId).Text}"));
        var previous = _history.FirstOrDefault(x => x.Id == a.RetryOf);
        Comparison.Visibility = Show(previous != null);
        Before.Text = "Previous\n" + previous?.Answer;
        After.Text = "Rewrite\n" + a.Answer;
        Retry.IsEnabled = !_history.Any(x => x.Id != a.Id && x.Mode == a.Mode && x.SubmittedUtc == null);
        OptIn.IsChecked = false;
        RefreshProvider();
        Access(() =>
        {
            if (_store.ReadReview(a.Id) is { } saved) ShowReview(saved);
        });
        Reference.BringIntoView();
    }

    private void Consent(object sender, RoutedEventArgs e) => RefreshProvider();

    private void RefreshProvider()
    {
        OptIn.Visibility = Show(_reviewer?.Available == true && !string.IsNullOrWhiteSpace(Answer.Text));
        Analyze.IsEnabled = _request == null && OptIn.IsChecked == true && _reviewer?.Available == true &&
            !string.IsNullOrWhiteSpace(Answer.Text);
        Disclosure.Text = _reviewer?.Available == true
            ? $"AI Review sends only the passage, source ideas and your answer to {_reviewer.Provider}. Feedback is for practice."
            : "Compare with the sample offline. Configure a provider in Settings → AI for optional feedback.";
    }

    private void ShowReview(Review review)
    {
        var previous = _session!.Current.RetryOf is Guid id ? _store.ReadReview(id) : null;
        Analysis.Text = string.Join("\n\n", review.Ideas.Select(i =>
        {
            var before = previous?.Ideas.FirstOrDefault(x => x.IdeaId == i.IdeaId)?.Status;
            var change = before != null && before != i.Status ? $"{before} → " : "";
            var source = _passage.Ideas.FirstOrDefault(x => x.Id == i.IdeaId)?.SentenceId;
            return $"{source}  ·  {change}{i.Status}   {i.Evidence}\n{i.HintVi}";
        })) + "\n\nGrammar\n" + string.Join("\n", review.Grammar)
            + "\n\nVocabulary\n" + string.Join("\n", review.Vocabulary)
            + "\n\nSuggested rewrite\n" + review.Rewrite;
    }

    private async void ReviewClick(object sender, RoutedEventArgs e)
    {
        if (!Analyze.IsEnabled || _reviewer == null || _session?.Current is not { SubmittedUtc: not null } submitted) return;
        using var request = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        _request = request;
        Analyze.IsEnabled = false;
        Notice.Text = "Reviewing…";
        try
        {
            var review = await _reviewer.ReviewAsync(_passage, submitted, request.Token, NativeLanguage?.Invoke() ?? "vi");
            if (_request != request || _session?.Current.Id != submitted.Id) return;
            Notice.Text = "";
            Access(() =>
            {
                _store.SaveReview(submitted.Id, review);
                ShowReview(review);
            });
            Analysis.BringIntoView();
        }
        catch (Exception)
        {
            if (_request == request) Notice.Text = "Review unavailable. Your answer is saved. Try AI Review again.";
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
        if (pending != null) Notice.Text = "";
    }

    private void RetryClick(object sender, RoutedEventArgs e)
    {
        if (_session?.Current is not { SubmittedUtc: not null } previous) return;
        _history = [.._history.Where(x => x.Id != previous.Id), previous];
        StartMode(previous.Mode, previous);
    }

    private void UnseenClick(object sender, RoutedEventArgs e) => UnseenRequested?.Invoke(_passage.Topic);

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

    private void Leave(object sender, RoutedEventArgs e)
    {
        Suspend();
        if (_dirty) return;
        _session = null;
        BackRequested?.Invoke();
    }
}
