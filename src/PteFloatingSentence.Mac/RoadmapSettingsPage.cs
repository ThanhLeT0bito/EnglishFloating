using Avalonia.Controls;
using Avalonia.Media;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows;
using PteFloatingSentence.Windows.Infrastructure;
using static PteFloatingSentence.Mac.SettingsUi;
using static PteFloatingSentence.Windows.RoadmapPresentation;

namespace PteFloatingSentence.Mac;

public sealed class RoadmapSettingsPage : UserControl, IDisposable
{
    private readonly Action<SettingsPageId>? _navigate;
    private readonly WritingHistoryBook _history;
    private readonly ScrollViewer _scroll = new();
    private readonly WritingPracticeView? _writing;
    private readonly GrammarSettingsPage? _grammar;
    private readonly PteWritingSettingsPage? _pte;
    private RoadmapSession? _daily;
    private RoadmapSessionSummary? _summary;
    public event Action? SwtRequested;
    internal Border SessionBanner { get; } = new() { Name = "SessionBanner", IsVisible = false };

    private void UpdateBanner()
    {
        SessionBanner.IsVisible = _daily is { IsFinished: false };
        if (_daily is not { IsFinished: false } run) { SessionBanner.Child = null; return; }
        var actions = Flow(Command("Roadmap", ReturnToRoadmap), Command(NextButtonText(run), Advance,
            run.IsCurrentDone ? "" : "secondary"), Command("End", FinishSession));
        var card = PanelCard(Pair(Copy(BannerText(run), 13, Primary, true), actions), true);
        card.Padding = new(10, 6);
        SessionBanner.Child = card;
    }

    private void FinishSession()
    {
        if (_daily == null) return;
        _daily.Changed -= UpdateBanner;
        _daily.Finish();
        _summary = _daily.Summarize(_history.Current, _history.Now);
        _daily = null;
        _writing?.LeaveGuidedPractice();
        UpdateBanner();
        ReturnToRoadmap();
        Render();
    }

    public RoadmapSettingsPage(MacAppController controller, Action<SettingsPageId>? navigate = null,
        WritingHistoryBook? history = null, GrammarSettingsPage? grammar = null, PteWritingSettingsPage? pte = null,
        WritingPracticeView? writing = null)
    {
        _ = controller;
        _navigate = navigate;
        _history = history ?? WritingHistoryBook.InMemory();
        _writing = writing;
        if (_writing != null)
        {
            _writing.StepCompleted += StepCompleted;
            _writing.LessonRequested += Learn;
            _writing.ReturnToRoadmap += ReturnToRoadmap;
        }
        _grammar = grammar;
        _pte = pte;
        if (grammar != null)
        {
            grammar.PracticeRequested += StartDrill;
            grammar.QuizPassed += LessonFinished;
        }
        if (_pte != null) _pte.AttemptChecked += PteChecked;
        Content = _scroll;
        AttachedToVisualTree += (_, _) => Render();
    }

    private void ReturnToRoadmap() => _navigate?.Invoke(SettingsPageId.Roadmap);

    private void StepCompleted(RoadmapStep step)
    {
        if (_daily is not { IsFinished: false } session) return;
        if (step.Kind == RoadmapStepKind.Drill || (!session.IsCurrentDone && session.Current.Kind == step.Kind &&
            session.Current.Topic?.Key == step.Topic?.Key && session.Current.Practice == step.Practice))
            _daily.Complete(step.Kind, step.Topic?.Key);
    }

    private void PteChecked(WritingLevel level)
    {
        if (_daily is { IsCurrentDone: false, Current.Practice: { Mode: WritingPracticeMode.PteWriting } exercise } && exercise.Level == level)
            _daily.Complete(_daily.Current.Kind);
    }

    private void LessonFinished(GrammarTopic topic)
    {
        if (_daily is { IsCurrentDone: false, Current: { Kind: RoadmapStepKind.Learn, Topic: { } target } } && target.Key == topic.Key)
            _daily.Complete(RoadmapStepKind.Learn, topic.Key);
    }

    private void Render()
    {
        var stage = _daily?.Stage ?? _history.CurrentRoadmapStage();
        var plan = _daily?.Steps ?? _history.TodayPlan();
        var body = Column();
        body.Spacing = 14;
        if (_summary != null)
            body.Children.Add(PanelCard(Pair(Copy(SummaryText(_summary), 14, Success),
                Command("Close", () => { _summary = null; Render(); }))));
        var today = Column(Copy(TodayTitle(stage), 17, Primary, true), Copy(StreakText(_history.Streak, _history.ChecksToday), 12, Success));
        var start = Command(StartButtonText(plan), () =>
        {
            _summary = null;
            _daily = new RoadmapSession(stage, plan, _history.Now);
            _daily.Changed += UpdateBanner;
            UpdateBanner();
            Render();
            Open(_daily.Current);
        }, "");
        start.IsVisible = plan.Count > 0 && _daily is not { IsFinished: false };
        var top = Column(Pair(today, _daily is { } session ? Command("Resume", () => Open(session.Current)) : start));
        for (int i = 0; i < plan.Count; i++)
        {
            var number = new Border { Width = 23, Height = 23, CornerRadius = new(12), BorderBrush = Brush.Parse("#3B82F6"),
                BorderThickness = new(1), Child = new TextBlock { Text = (i + 1).ToString(), FontSize = 12, Foreground = Sky,
                    HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center } };
            top.Children.Add(Pair(number, Copy(StepLine(plan[i])), "Auto,*"));
        }
        if (plan.Count == 0) top.Children.Add(Hint("All stages complete. Choose a stage below to practice again."));
        body.Children.Add(PanelCard(top, true));
        body.Children.Add(Column(Heading("Your path"), Hint("Pass the quick checks and drills, then reach the writing target for each stage.")));
        foreach (var (progress, state) in _history.RoadmapOverview())
            body.Children.Add(StageCard(progress, state));
        _scroll.Content = body;
        _scroll.Offset = default;
    }

    private Control StageCard(RoadmapStageProgress progress, RoadmapStageState state)
    {
        var stage = progress.Stage;
        var current = state == RoadmapStageState.Current;
        var color = Brush.Parse(StateColor(state));
        var badge = new Border { Background = color, CornerRadius = new(18), Width = 34, Height = 34,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top,
            Child = new TextBlock { Text = progress.IsComplete ? "✓" : stage.Number.ToString(), Foreground = Brushes.White,
                FontWeight = FontWeight.Bold, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center } };
        var content = Column(Pair(Heading(StageTitle(stage)), Copy($"{stage.Cefr}   ·   {StateLabel(state)}", 12, current ? Sky : Subtle, true)),
            Hint(stage.Goal), Pair(new ProgressBar { Value = progress.Percent, Maximum = 100, Height = 5,
                Foreground = color, Background = Brush.Parse("#334155"), VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center },
                Hint(PercentText(progress))));
        var topics = Flow();
        foreach (var topic in progress.Topics)
        {
            var button = Command(topic.Topic.Name, () => Learn(topic.Topic));
            button.Padding = new(9, 5);
            button.Foreground = topic.QuizPassed || topic.DrillPassed || topic.Status == GrammarTopicStatus.NeedsReview
                ? Brush.Parse(TopicColor(topic)) : Primary;
            ToolTip.SetTip(button, TopicTooltip(topic));
            topics.Children.Add(button);
        }
        if (topics.Children.Count > 0) content.Children.Add(topics);
        var actions = Flow();
        foreach (var exercise in stage.Practices)
        {
            var button = Command(PracticeLabel(exercise), () => Open(new RoadmapStep(RoadmapStepKind.Apply, null, exercise, RoadmapRules.ApplySentences, [])));
            ToolTip.SetTip(button, PracticeTooltip(exercise));
            actions.Children.Add(button);
        }
        if (stage.Number == 6) actions.Children.Add(Command("Practice SWT", () => SwtRequested?.Invoke()));
        if (current)
        {
            bool chosen = _history.Current.RoadmapStageKey == stage.Key;
            content.Children.Add(Copy(StageModeText(chosen), 12, Sky, true));
            if (progress.Topics.Count > 0)
                content.Children.Add(Flow(Hint(ChecklistMark(progress.LessonsComplete) + " " + ChecklistLessons(progress)),
                    Hint(ChecklistMark(progress.DrillsComplete) + " " + ChecklistDrills(progress))));
            content.Children.Add(Hint(ChecklistMark(progress.SentencesComplete) + " " + ChecklistSentences(progress)));
            content.Children.Add(Hint(ChecklistMark(progress.NeedsReview.Count == 0) + " " + ChecklistReview(progress)));
            if (chosen) actions.Children.Add(Command("Follow my progress", () => Choose(null)));
        }
        else if (stage.IsAvailable)
            actions.Children.Add(Command(progress.IsComplete ? "Practice this stage again" : "Set as my stage", () => Choose(stage.Key), ""));
        content.Children.Add(actions);
        return Pair(badge, PanelCard(content, current), "Auto,*");
    }

    private void Choose(string? key)
    {
        if (_daily != null) FinishSession();
        _summary = null;
        _history.ChooseRoadmapStage(key);
        Render();
    }

    private void Advance()
    {
        if (_daily == null) return;
        if (!_daily.Advance()) { FinishSession(); return; }
        _writing?.LeaveGuidedPractice();
        Open(_daily.Current);
    }

    private void Learn(GrammarTopic topic)
    {
        _navigate?.Invoke(SettingsPageId.Grammar);
        if (_grammar != null && _grammar.CurrentTopicKey != topic.Key) _ = _grammar.OpenTopicAsync(topic);
    }

    private void StartDrill(GrammarTopic topic)
    {
        var planned = _daily?.Steps.FirstOrDefault(s => s.Kind == RoadmapStepKind.Drill && s.Topic?.Key == topic.Key);
        if (_daily is { IsCurrentDone: true, Current.Kind: RoadmapStepKind.Learn } session &&
            session.Current.Topic?.Key == topic.Key && !session.IsLastStep &&
            session.Steps[session.Index + 1] == planned)
        {
            Advance();
            return;
        }
        _navigate?.Invoke(SettingsPageId.Writing);
        var step = planned ?? new RoadmapStep(RoadmapStepKind.Drill, topic,
            new RoadmapPractice(WritingPracticeMode.Translate, WritingLevel.Easy), GrammarProgressRules.DrillLength, []);
        if (_writing != null) _ = _writing.StartStepAsync(step);
    }

    private void Open(RoadmapStep step)
    {
        if (step.Kind == RoadmapStepKind.Learn && step.Topic != null) { Learn(step.Topic); return; }
        if (step.Practice.Mode == WritingPracticeMode.PteWriting)
        {
            _navigate?.Invoke(SettingsPageId.PteWriting);
            if (_pte != null && !(_daily?.Current == step && _daily.IsCurrentDone)) _ = _pte.StartRoadmapAsync(step.Practice.Level);
            return;
        }
        _navigate?.Invoke(SettingsPageId.Writing);
        if (_writing != null && !(_daily?.Current == step && _daily.IsCurrentDone)) _ = _writing.StartStepAsync(step);
    }

    public void Dispose()
    {
        if (_daily != null) _daily.Changed -= UpdateBanner;
        if (_pte != null) _pte.AttemptChecked -= PteChecked;
        if (_writing != null)
        {
            _writing.StepCompleted -= StepCompleted;
            _writing.LessonRequested -= Learn;
            _writing.ReturnToRoadmap -= ReturnToRoadmap;
        }
        if (_grammar != null)
        {
            _grammar.PracticeRequested -= StartDrill;
            _grammar.QuizPassed -= LessonFinished;
        }
    }
}

public enum SettingsPageId
{
    Sentences,
    Display,
    Practice,
    Flashcards,
    PteWriting,
    Roadmap,
    Grammar,
    Review,
    Ai,
    Writing,
    PteSkills,
    LiveTranscript,
    Conversation
}
