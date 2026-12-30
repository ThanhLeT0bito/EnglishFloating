using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows;
using PteFloatingSentence.Windows.Infrastructure;
using static PteFloatingSentence.Mac.SettingsUi;
using static PteFloatingSentence.Windows.WritingPresentation;

namespace PteFloatingSentence.Mac;

/// <summary>The two surfaces share preferences and history, but never an answer or an AI request.</summary>
public sealed partial class WritingPracticeView : UserControl, IDisposable
{
    private readonly MacAppController _controller;
    private readonly WritingHistoryBook _history;
    private readonly WritingSession _session;
    private readonly IWritingCoach _trainerCoach;
    private readonly ISentenceAudioPlayback? _audio;
    private readonly DeepAnalysisPanel _analysis;
    private readonly bool _floating;
    private readonly ScrollViewer _scroll = new();
    private readonly StackPanel _body = Column();
    private readonly StackPanel _prompt = Column();
    private readonly StackPanel _status = Column();
    private readonly StackPanel _tips = Column();
    private readonly StackPanel _retype = Column();
    private readonly StackPanel _result = Column();
    private readonly StackPanel _guided = Column();
    private readonly TextBox _answer = new() { Name = "WritingAnswer", TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, FontSize = 15 };
    private readonly Button _check;
    private readonly Button _tip;
    private readonly Button _next;
    private readonly Button _generate;
    private readonly TextBlock _answerLabel = Heading("");
    private readonly TextBlock _hint = Hint("");
    private readonly StackPanel _editor = Column();
    private readonly TextBlock _soundStatus = Copy("", 12, Error);
    private bool _disposed;
    private int _requestVersion;
    private bool _playing;
    private bool _resultOpen = true;
    private bool _tipsOpen = true;
    private GuidedPractice? _run;
    private GrammarDrill? _drill;
    private RoadmapStep? _step;
    private bool _completed => _run?.IsComplete == true;
    private AppSettings Settings => _controller.Settings;
    public event Action? ExitRequested;
    public event Action? OpenFloating;
    public event Action<GrammarTopic>? OpenLesson;
    public event Action<RoadmapStep>? StepCompleted;
    internal event Action<GrammarTopic>? LessonRequested;
    public event Action? ReturnToRoadmap;

    public WritingPracticeView(MacAppController controller, IWritingCoach coach, WritingHistoryBook history,
        ISentenceAudioPlayback? audio = null, bool floating = false)
    {
        _controller = controller;
        _history = history;
        _audio = audio;
        _floating = floating;
        _trainerCoach = coach;
        _session = new WritingSession(coach) { History = history };
        _analysis = new DeepAnalysisPanel(coach, () => Settings.WritingExplanationLanguage);
        _optionsOpen = !floating;
        _generate = Command("Generate sentence", () => SafeRun(GenerateAsync), "");
        _check = Command("Check", () => SafeRun(CheckAsync), "");
        _tip = Command("Tip", Reveal);
        _tip.Name = "WritingTip";
        _tip.Foreground = Brush.Parse("#FBBF24");
        _next = Command(floating ? "→" : "Skip", () => SafeRun(GenerateAsync));
        _next.Name = "WritingNext";
        ToolTip.SetTip(_next, "Next sentence");
        ToolTip.SetTip(_tip, "Reveal the next hint (Ctrl+H)");
        _answer.AddHandler(KeyDownEvent, AnswerKey, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        _answer.MinHeight = floating ? 38 : 78;
        _answer.MaxHeight = floating ? 100 : 190;
        _answer.VerticalContentAlignment = floating ? VerticalAlignment.Center : VerticalAlignment.Top;
        _body.Spacing = floating ? 8 : 13;
        _scroll.Content = _body;
        _soundStatus.IsVisible = false;
        if (floating)
        {
            // Reserve two prompt lines during generation so the native surface stays the same size on arrival.
            _prompt.MinHeight = 46;
            var exit = Command("✕", () => ExitRequested?.Invoke());
            ToolTip.SetTip(exit, "Exit writing (Esc)");
            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            foreach (var button in new[] { _check, _tip, _next, exit })
            {
                button.Padding = new Thickness(10, 6);
                button.MinHeight = 34;
                button.VerticalContentAlignment = VerticalAlignment.Center;
                button.Focusable = false;
                actions.Children.Add(button);
            }
            _next.FontSize = 17;
            _body.Children.Add(Pair(_answer, actions));
            _body.Children.Add(_retype);
        }
        else
        {
            _body.Children.Add(_guided);
            _body.Children.Add(_options);
        }
        _body.Children.Add(_status);
        _body.Children.Add(_prompt);
        _body.Children.Add(_soundStatus);
        _body.Children.Add(_tips);
        if (floating) _body.Children.Add(_options);
        else
        {
            _editor.Children.Add(_answerLabel);
            _editor.Children.Add(_answer);
            _editor.Children.Add(_retype);
            _editor.Children.Add(Pair(_hint, Flow(_check, _next)));
            _body.Children.Add(_editor);
        }
        _body.Children.Add(_result);
        if (!floating) _body.Children.Add(_notebook);
        if (floating) Content = _scroll;
        else
        {
            var footer = Pair(Hint("Writing preferences and saved sentences are stored automatically."),
                Command("Open floating writing", () => OpenFloating?.Invoke()));
            Grid.SetRow(footer, 1);
            Content = new Grid { RowDefinitions = new RowDefinitions("*,Auto"), RowSpacing = 12, Children = { _scroll, footer } };
        }
        _session.StateChanged += Render;
        AttachedToVisualTree += (_, _) =>
        {
            _controller.Changed += SettingsChanged;
            _history.Changed += HistoryChanged;
            Render();
            if (!_floating) _session.PrepareWriting();
        };
        DetachedFromVisualTree += (_, _) =>
        {
            _controller.Changed -= SettingsChanged;
            _history.Changed -= HistoryChanged;
        };
        Render();
    }

    private void SettingsChanged(object? sender, EventArgs args) { if (!_disposed) RenderOptions(); }
    private void HistoryChanged() { if (_disposed) return; RenderOptions(); RenderNotebook(); }

    private async void SafeRun(Func<Task> action)
    {
        try { await action(); }
        catch { /* errors handled by session or UI state */ }
    }

    public async Task ActivateAsync()
    {
        Render();
        if (_session.Prompt == null && !_session.IsBusy) await GenerateAsync();
        else FocusAnswer();
    }

    public void Deactivate()
    {
        ++_requestVersion;
        _session.Cancel();
        StopAudio();
    }

    public async Task StartStepAsync(RoadmapStep step)
    {
        if (_step == step && (_session.IsBusy || _session.Prompt != null) && !_completed) { FocusAnswer(); return; }
        ++_requestVersion;
        _session.Cancel();
        _step = step;
        _run = GuidedPractice.ForStep(step);
        _drill = step.Kind == RoadmapStepKind.Drill && step.Topic != null ? new GrammarDrill(step.Topic, step.Sentences) : null;
        await GenerateAsync();
    }

    private void EndRun()
    {
        LeaveGuidedPractice();
        ReturnToRoadmap?.Invoke();
    }

    internal void LeaveGuidedPractice()
    {
        if (_run == null) return;
        Deactivate();
        _step = null;
        _run = null;
        _drill = null;
        _optionsOpen = true;
        Render();
    }

    private async Task GenerateAsync()
    {
        if (_session.IsBusy || _completed || _disposed) return;
        StopAudio();
        _answer.Text = "";
        _saved.Text = "";
        _tipsOpen = _resultOpen = true;
        _scroll.Offset = default;
        var s = Settings;
        _session.Mode = _run?.Practice.Mode ?? s.WritingPracticeMode;
        if (_drill != null) _session.Mode = GrammarDrill.ModeFor(_session.Mode);
        if (_session.Mode == WritingPracticeMode.PteWriting) _session.Mode = WritingPracticeMode.Translate;
        _session.RetypeEnabled = s.WritingRetypeEnabled;
        var focus = _run?.FocusTags ?? (s.WritingFocusWeakPoints && _history.CanPracticeWeakPoints ? _history.WeakTags() : []);
        var version = ++_requestVersion;
        await _session.GenerateAsync(SelectedTopics(), _run?.Practice.Level ?? s.WritingLevel, s.WritingExplanationLanguage, focus, _run?.Topic);
        await AfterRequest(version);
    }

    private async Task AfterRequest(int version)
    {
        if (version != _requestVersion || _disposed || _session.Error != null || _session.Prompt is not { } prompt) return;
        if (_session.State == WritingSessionState.Answering)
        {
            _optionsOpen = false;
            RenderOptions();
            FocusAnswer();
            if (_session.PromptMode == WritingPracticeMode.Dictation && IsEffectivelyVisible)
                await Play(prompt.ReferenceEnglish);
        }
        else if (_session.State == WritingSessionState.Reviewed && _session.Feedback is { } feedback)
        {
            if (_run?.Record(prompt, feedback) == true && _step != null) StepCompleted?.Invoke(_step);
            if (_drill?.Record(prompt, feedback) == true) _history.RecordDrill(_drill.ToResult(_history.Now));
            if (_session.IsRetyping) _answer.Text = "";
            Render();
            FocusAnswer();
            if (!_session.IsRetyping) await AutoPlay();
        }
    }

    private async Task CheckAsync()
    {
        if (_session.IsBusy || _session.Prompt == null || _disposed) return;
        if (_session.IsRetyping)
        {
            var match = _session.SubmitRetype(_answer.Text);
            FocusAnswer();
            if (match?.IsMatch == true) await AutoPlay();
            return;
        }
        if (_completed) return;
        _session.RetypeEnabled = Settings.WritingRetypeEnabled;
        _resultOpen = true;
        _saved.Text = "";
        var version = ++_requestVersion;
        await _session.CheckAsync(_answer.Text, Settings.WritingExplanationLanguage);
        await AfterRequest(version);
    }

    private void FocusAnswer()
    {
        if (!IsEffectivelyVisible || _disposed || _session.Prompt == null) return;
        _answer.Focus();
        _answer.BringIntoView();
    }

    private void Reveal()
    {
        if (_session.IsBusy || _session.PromptMode == WritingPracticeMode.Dictation) return;
        _tipsOpen = true;
        if (_session.RevealNextTip()) FocusAnswer();
    }

    private async void AnswerKey(object? sender, KeyEventArgs e)
    {
        try
        {
            if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Key == Key.H)
            {
                e.Handled = true;
                Reveal();
            }
            else if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Key == Key.Space)
            {
                e.Handled = true;
                await Listen(e.KeyModifiers.HasFlag(KeyModifiers.Shift));
            }
            else if (e.Key == Key.Enter && !e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            {
                e.Handled = true;
                switch (_session.EnterActionFor(_answer.Text))
                {
                    case WritingEnterAction.Next: if (_completed) EndRun(); else await GenerateAsync(); break;
                    case WritingEnterAction.Check:
                    case WritingEnterAction.Retype: await CheckAsync(); break;
                }
            }
        }
        catch { /* errors handled by session or UI state */ }
    }

    private Task Listen(bool slow)
    {
        if (_session.Prompt is not { } p || !ShowsListenBar(_session.PromptMode)) return Task.CompletedTask;
        return Play(WritingModes.ListenText(p, _session.PromptMode), slow);
    }

    private Task AutoPlay() => Settings.WritingAutoPlayCorrected && IsEffectivelyVisible ? Play(EnglishAnswer()) : Task.CompletedTask;

    private async Task Play(string text, bool slow = false)
    {
        if (_audio == null || _disposed || string.IsNullOrWhiteSpace(text)) return;
        var version = _requestVersion;
        FocusAnswer();
        _playing = true;
        try
        {
            await _audio.ToggleAsync(text, Settings.TtsVoice, slow ? SlowSpeed(Settings.TtsSpeed) : NormalSpeed(Settings.TtsSpeed));
            if (_disposed || version != _requestVersion) return;
            _playing = _audio.State.IsPlaying;
            _soundStatus.Text = _audio.State.Error;
        }
        catch (Exception ex)
        {
            _playing = false;
            if (_disposed || version != _requestVersion) return;
            _soundStatus.Text = ex.Message;
        }
        _soundStatus.IsVisible = !string.IsNullOrEmpty(_soundStatus.Text);
    }

    private void StopAudio()
    {
        if (_playing) _audio?.Stop();
        _playing = false;
        _soundStatus.IsVisible = false;
    }

    private void Render()
    {
        if (_disposed) return;
        var session = _session;
        var mode = session.PromptMode;
        _generate.IsEnabled = !_session.IsBusy;
        _answer.IsReadOnly = session.Prompt == null || session.IsBusy || (_completed && !session.IsRetyping);
        _answer.PlaceholderText = AnswerPlaceholder(mode, session.IsRetyping);
        _answerLabel.Text = AnswerLabel(mode, session.IsRetyping);
        _hint.Text = AnswerHint(mode, session.IsRetyping);
        _editor.IsVisible = session.Prompt != null;
        _check.Content = CheckButtonText(session.State, session.IsRetyping);
        _check.IsEnabled = !_answer.IsReadOnly;
        _next.IsEnabled = !session.IsBusy && !_completed;
        _tip.IsVisible = mode != WritingPracticeMode.Dictation;
        _tip.IsEnabled = !session.IsBusy && session.CanRevealTip;
        var tip = TipButtonText(session.TipsRevealed, session.AvailableTipTiers.Count);
        _tip.Content = _floating ? "💡 " + tip.Replace("Tip ", "") : tip;
        _status.Children.Clear();
        var message = BusyText(session.State) ?? session.Error;
        _status.IsVisible = !string.IsNullOrEmpty(message);
        if (_floating) _status.MinHeight = session.Prompt == null ? _prompt.MinHeight : 0;
        if (_status.IsVisible)
        {
            var label = Copy(message, 13, session.IsBusy ? Sky : Error);
            if (session.CanRetry)
                _status.Children.Add(Pair(label, Command("Retry", () => SafeRun(async () => { var version = ++_requestVersion; await session.RetryAsync(); await AfterRequest(version); }))));
            else _status.Children.Add(label);
        }
        _retype.Children.Clear();
        _retype.IsVisible = session.RetypeTarget != null && !session.RetypeSkipped;
        if (_retype.IsVisible)
        {
            var label = Copy(RetypeMessage(session.LastRetype), 13, session.LastRetype?.IsMatch == true ? Success : Sky, true);
            if (session.IsRetyping) _retype.Children.Add(Pair(label, Command("Skip retype", () => { session.SkipRetype(); FocusAnswer(); })));
            else _retype.Children.Add(label);
        }
        _guided.IsVisible = _run != null;
        _guided.Children.Clear();
        if (_run is { } run)
        {
            var progress = _completed ? (_drill == null ? RoadmapPresentation.GuidedSummary(run) : GrammarPresentation.DrillSummary(_drill))
                : RoadmapPresentation.GuidedProgress(run);
            var actions = Flow();
            if (_step?.Topic is { } topic)
                actions.Children.Add(Command("Lesson", () => LessonRequested?.Invoke(topic)));
            if (_completed && _drill != null && _step is { } step)
                actions.Children.Add(Command("Practice again", () => SafeRun(() => StartStepAsync(step)), ""));
            actions.Children.Add(Command(_completed ? "Finish" : "End practice", EndRun));
            _guided.Children.Add(PanelCard(Column(Heading(progress), actions), true));
        }
        RenderOptions();
        RenderPrompt();
        RenderResult();
        RenderNotebook();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _controller.Changed -= SettingsChanged;
        _history.Changed -= HistoryChanged;
        StopAudio();
        _analysis.Update(null);
        _session.StateChanged -= Render;
        _session.Dispose();
    }
}
