using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows;
using static PteFloatingSentence.Mac.SettingsUi;
using static PteFloatingSentence.Windows.WritingPresentation;

namespace PteFloatingSentence.Mac;

public sealed partial class WritingPracticeView
{
    private readonly StackPanel _options = Column();
    private readonly StackPanel _notebook = Column();
    private readonly TextBox _topicName = new() { Width = 210, PlaceholderText = "New topic", Name = "WritingTopic" };
    private readonly TextBlock _topicError = Copy("", 12, Error);
    private readonly TextBlock _saved = Copy("", 12, Success);
    private Guid? _saveList;
    private bool _optionsOpen;
    private bool _notebookOpen;
    private MistakeTrainerView? _trainer;

    private IReadOnlyList<string> SelectedTopics() => WritingTopicRules.SelectedTopics(Settings).Select(t => t.Name).ToArray();

    private static Button Toggle(string title, bool open, Action toggle)
    {
        var button = Command((open ? "⌄  " : "›  ") + title, toggle);
        button.Background = Brushes.Transparent;
        button.BorderThickness = new(0);
        button.Padding = new(4, 6);
        button.HorizontalContentAlignment = HorizontalAlignment.Left;
        button.HorizontalAlignment = HorizontalAlignment.Stretch;
        button.Content = Copy((string)button.Content!, 13, bold: true);
        return button;
    }

    private static Button Choice(string name, bool selected, Action action)
    {
        var button = Command(name, action, selected ? "" : "secondary");
        button.Padding = new(10, 6);
        button.CornerRadius = new(7);
        button.FontSize = 12;
        return button;
    }

    private static void Detach(Control control)
    {
        if (control.Parent is Panel parent) parent.Children.Remove(control);
    }

    private void RenderOptions()
    {
        _options.Children.Clear();
        _options.IsVisible = _run == null;
        if (_run != null) return;
        var s = Settings;
        var mode = s.WritingPracticeMode == WritingPracticeMode.PteWriting ? WritingPracticeMode.Translate : s.WritingPracticeMode;
        var title = _floating ? "Topics & level" : "Practice options";
        var summary = SetupSummary(SelectedTopics(), s.WritingLevel, s.WritingExplanationLanguage, mode, s.WritingFocusWeakPoints);
        var toggle = Toggle(title + (_optionsOpen ? "" : "    ·    " + summary), _optionsOpen, () =>
        {
            _optionsOpen = !_optionsOpen;
            RenderOptions();
        });
        toggle.Name = "WritingOptions";
        Detach(_generate);
        var content = Column(_floating ? toggle : Pair(toggle, _generate));
        if (_floating)
            _options.Children.Add(new Border { Height = 1, Background = Brush.Parse("#334155") });
        _options.Children.Add(_floating ? content : PanelCard(content));
        if (!_optionsOpen) return;

        if (!_floating) content.Children.Add(Copy("Topics", 13, Sky, true));
        content.Children.Add(Hint("Pick one or more topics. With none selected, sentences mix all built-in topics."));
        var chips = Flow();
        foreach (var topic in WritingTopicRules.AllTopics(s))
        {
            var chip = Choice(topic.Name, s.SelectedWritingTopicKeys.Contains(topic.Key),
                () => _controller.Update(WritingTopicRules.ToggleSelection(Settings, topic.Key)));
            if (WritingTopics.IsCustomKey(topic.Key))
            {
                var remove = Command("×", () => _controller.Update(WritingTopicRules.RemoveCustom(Settings, topic.Key)));
                remove.Padding = new(6, 4);
                ToolTip.SetTip(remove, $"Remove {topic.Name}");
                chips.Children.Add(Pair(chip, remove, "Auto,Auto"));
            }
            else chips.Children.Add(chip);
        }
        content.Children.Add(chips);
        Detach(_topicName);
        Detach(_topicError);
        var add = Command("+ Add topic", () =>
        {
            var (updated, validation) = WritingTopicRules.AddCustom(Settings, _topicName.Text);
            _topicError.Text = validation.Error;
            _topicError.IsVisible = !validation.IsValid;
            if (!validation.IsValid) return;
            _topicName.Text = "";
            _controller.Update(WritingTopicRules.ToggleSelection(updated, updated.CustomWritingTopics[^1].Key));
        });
        _topicError.IsVisible = !string.IsNullOrEmpty(_topicError.Text);
        content.Children.Add(Flow(_topicName, add, _topicError));
        var levels = Flow(Copy("Level", 12, Subtle));
        foreach (var level in Enum.GetValues<WritingLevel>())
            levels.Children.Add(Choice(LevelLabel(level), s.WritingLevel == level, () => _controller.Update(Settings with { WritingLevel = level })));
        levels.Children.Add(Copy("Explain in", 12, Subtle));
        foreach (var language in Enum.GetValues<WritingExplanationLanguage>())
            levels.Children.Add(Choice(language == WritingExplanationLanguage.English ? "English" : "Tiếng Việt",
                s.WritingExplanationLanguage == language, () => _controller.Update(Settings with { WritingExplanationLanguage = language })));
        content.Children.Add(levels);
        var modes = Flow(Copy("Mode", 12, Subtle));
        foreach (var option in Enum.GetValues<WritingPracticeMode>().Where(m => m != WritingPracticeMode.PteWriting))
            modes.Children.Add(Choice(ModeLabel(option), mode == option, () => _controller.Update(Settings with { WritingPracticeMode = option })));
        content.Children.Add(modes);
        CheckBox Switch(string name, bool value, string help, Action<bool> set)
        {
            var box = new CheckBox { Content = Copy(name, 12), IsChecked = value, MinHeight = 25 };
            ToolTip.SetTip(box, help);
            box.IsCheckedChanged += (_, _) => set(box.IsChecked == true);
            return box;
        }
        var weak = Switch(WeakPointsText(_history.CanPracticeWeakPoints, _history.WeakTags(), _history.RecentMistakeCount),
            s.WritingFocusWeakPoints, WeakPointsOptionHelp, value => _controller.Update(Settings with { WritingFocusWeakPoints = value }));
        weak.IsEnabled = _history.CanPracticeWeakPoints;
        content.Children.Add(Flow(
            Switch("Retype the corrected sentence", s.WritingRetypeEnabled, RetypeOptionHelp,
                value => _controller.Update(Settings with { WritingRetypeEnabled = value })),
            Switch("Play the corrected sentence after checking", s.WritingAutoPlayCorrected, AutoPlayOptionHelp,
                value => _controller.Update(Settings with { WritingAutoPlayCorrected = value })), weak));
        if (_session.Prompt != null) content.Children.Add(Hint("Topic, level and mode changes apply to the next sentence."));
    }

    private void RenderPrompt()
    {
        _prompt.Children.Clear();
        _tips.Children.Clear();
        _prompt.IsVisible = _session.Prompt != null;
        _tips.IsVisible = false;
        if (_session.Prompt is not { } prompt) return;
        var mode = _session.PromptMode;
        var hidden = mode == WritingPracticeMode.Dictation && _session.Feedback == null;
        var content = Column();
        var call = CallText(prompt.Call, _session.PromptWasPrefetched);
        var meta = Hint(PromptMeta(prompt));
        if (!_floating)
        {
            Detach(_tip);
            content.Children.Add(Pair(Column(Copy(PromptHeader(mode), 14, Sky, true), meta), _tip));
        }
        if (ShowsListenBar(mode))
        {
            var play = Command("▶ Listen", () => SafeRun(() => Listen(false)));
            var slow = Command("Slow", () => SafeRun(() => Listen(true)));
            play.Focusable = slow.Focusable = false;
            play.IsEnabled = slow.IsEnabled = _audio != null;
            var controls = Flow(play, slow);
            if (hidden) controls.Children.Add(Hint(DictationPromptText));
            content.Children.Add(controls);
        }
        if (!hidden)
        {
            var question = Copy(WritingModes.PromptText(prompt, mode), _floating ? 18 : 19, bold: true);
            if (_floating) question.LineHeight = 23;
            content.Children.Add(question);
        }
        var instruction = InstructionText(prompt, mode);
        if (instruction.Length > 0) content.Children.Add(Copy(instruction, 13, Sky));
        var meaning = MeaningLine(prompt, mode);
        if (meaning.Length > 0 && _session.Feedback != null) content.Children.Add(Hint(meaning));
        if (_floating)
        {
            meta.FontSize = 11;
            meta.Foreground = Brush.Parse("#93C5FD");
            meta.TextAlignment = TextAlignment.Right;
            var details = Column(meta);
            details.Spacing = 2;
            details.MaxWidth = 190;
            details.VerticalAlignment = VerticalAlignment.Top;
            if (call.Length > 0)
            {
                var model = Copy(call, 10.5, Subtle);
                model.TextAlignment = TextAlignment.Right;
                details.Children.Add(model);
            }
            _prompt.Children.Add(Pair(content, details));
        }
        else
        {
            if (call.Length > 0) content.Children.Add(Hint(call));
            _prompt.Children.Add(PanelCard(content, true));
        }
        var tiers = _session.RevealedTipTiers;
        if (tiers.Count == 0 || mode == WritingPracticeMode.Dictation) return;
        _tips.IsVisible = true;
        var tips = Column(Toggle("Tips    ·    " + TipsSummary(tiers), _tipsOpen, () => { _tipsOpen = !_tipsOpen; RenderPrompt(); }));
        if (_tipsOpen)
        {
            if (tiers.Contains(WritingTipTier.Vocabulary))
                foreach (var item in prompt.Tips.Vocabulary) tips.Children.Add(Copy(VocabularyLine(item, mode), 13, Success));
            if (tiers.Contains(WritingTipTier.Grammar)) tips.Children.Add(Copy(prompt.Tips.Grammar));
            if (tiers.Contains(WritingTipTier.Starter)) tips.Children.Add(Copy(prompt.Tips.Starter, 14, Sky, true));
        }
        _tips.Children.Add(PanelCard(tips));
    }

    private string EnglishAnswer() => _session.Prompt is { } prompt && _session.Feedback is { } feedback
        ? WritingModes.EnglishResult(prompt, feedback, _session.FeedbackMode) : "";

    private void RenderResult()
    {
        Detach(_analysis);
        _analysis.Update(_session);
        _result.Children.Clear();
        _result.IsVisible = _session.Feedback != null;
        if (_session.Feedback is not { } feedback) return;
        var verdict = $"{feedback.Score}/100   {VerdictLabel(feedback.Verdict)}";
        var color = Brush.Parse(VerdictColor(feedback.Verdict));
        var content = Column();
        _result.Children.Add(PanelCard(content));
        if (_floating)
        {
            content.Children.Add(Toggle("Result    ·    " + verdict, _resultOpen, () => { _resultOpen = !_resultOpen; RenderResult(); }));
            if (!_resultOpen) return;
        }
        else content.Children.Add(Flow(Copy(verdict, 19, color, true), Hint(TipsUsedText(_session.TipsUsedForFeedback))));
        if (!string.IsNullOrWhiteSpace(feedback.Summary)) content.Children.Add(Copy(feedback.Summary));
        var answer = _session.LastAnswer ?? "";
        var marked = Copy("", 14);
        foreach (var part in SplitAnswer(answer, WritingFeedbackRules.MapHighlights(answer, feedback.Issues)))
        {
            var run = new Run(part.Text);
            if (part.IssueIndex is int index)
            {
                run.Foreground = Brush.Parse(IssueColor(feedback.Issues[index].Type));
                run.TextDecorations = TextDecorations.Underline;
            }
            marked.Inlines!.Add(run);
        }
        if (!_floating) content.Children.Add(Hint("Your answer"));
        content.Children.Add(marked);
        if (feedback.Issues.Count == 0) content.Children.Add(Copy("No mistakes found. Well done!", 13, Success));
        foreach (var issue in feedback.Issues)
        {
            content.Children.Add(Copy($"{IssueLabel(issue.Type)}   ·   {IssueText(issue)}", 13, Error, true));
            if (!string.IsNullOrWhiteSpace(issue.Explanation)) content.Children.Add(Hint(issue.Explanation));
        }
        if (feedback.Suggestions.Count > 0) content.Children.Add(Copy("Suggestions (optional)", 13, Sky, true));
        foreach (var suggestion in feedback.Suggestions)
        {
            content.Children.Add(Copy($"{IssueLabel(suggestion.Type)}   ·   {IssueText(suggestion)}", 13, Sky));
            if (!string.IsNullOrWhiteSpace(suggestion.Explanation)) content.Children.Add(Hint(suggestion.Explanation));
        }
        var repeated = _history.RepeatedTopics(feedback.Issues).FirstOrDefault();
        if (repeated != null && OpenLesson != null)
            content.Children.Add(Command(GrammarPresentation.RepeatHint(repeated), () => OpenLesson(repeated.Topic)));
        if (!_floating) content.Children.Add(Hint("Corrected sentence"));
        var audio = Command("🔊", () => SafeRun(() => Play(EnglishAnswer())));
        audio.Focusable = false;
        audio.IsEnabled = _audio != null;
        ToolTip.SetTip(audio, "Play English sentence");
        content.Children.Add(Pair(Copy(feedback.CorrectedSentence, 15, Success, true), audio));
        if (!string.IsNullOrWhiteSpace(feedback.NaturalAlternative))
            content.Children.Add(Copy("Natural alternative · " + feedback.NaturalAlternative, 13, Sky));
        var actions = Flow();
        if (!_floating)
        {
            var lists = new ComboBox { Width = 190, ItemsSource = Settings.StudyLists.Select(l => new ComboBoxItem { Tag = l.Id, Content = l.Name }).ToArray() };
            lists.SelectedItem = lists.Items.OfType<ComboBoxItem>().FirstOrDefault(i => Equals(i.Tag, _saveList ?? Settings.ActiveListId))
                ?? lists.Items.OfType<ComboBoxItem>().FirstOrDefault();
            _saveList = (lists.SelectedItem as ComboBoxItem)?.Tag as Guid?;
            lists.SelectionChanged += (_, _) => _saveList = (lists.SelectedItem as ComboBoxItem)?.Tag as Guid?;
            actions.Children.Add(lists);
        }
        actions.Children.Add(Command("Save to study list", SaveSentence));
        if (!_floating && !_completed) actions.Children.Add(Command("Next sentence", () => SafeRun(GenerateAsync), ""));
        content.Children.Add(actions);
        Detach(_saved);
        _saved.IsVisible = !string.IsNullOrEmpty(_saved.Text);
        content.Children.Add(_saved);
        content.Children.Add(_analysis);
        var call = CallText(feedback.Call);
        if (call.Length > 0) content.Children.Add(Hint(call));
    }

    private void SaveSentence()
    {
        var draft = new StudyListDraft(Settings, _controller.Update);
        var target = _floating ? Settings.ActiveListId : _saveList ?? Settings.ActiveListId;
        var result = draft.AddSentenceToList(target, EnglishAnswer());
        if (result.IsValid) result = draft.Save();
        _saved.Foreground = result.IsValid ? Success : Error;
        _saved.Text = result.IsValid ? $"Saved to {Settings.StudyLists.First(l => l.Id == target).Name}." : result.Error;
        _saved.IsVisible = true;
    }

    private void RenderNotebook()
    {
        if (_floating) return;
        if (_trainer != null) return;
        _notebook.Children.Clear();
        var title = $"My mistakes    ·    {_history.RecentMistakeCount} in the last 30 days";
        var toggle = Toggle(title, _notebookOpen, () => { _notebookOpen = !_notebookOpen; RenderNotebook(); });
        toggle.Name = "WritingNotebook";
        var content = Column(toggle);
        _notebook.Children.Add(PanelCard(content));
        if (!_notebookOpen) return;
        content.Children.Add(Command("Practise mistakes", () =>
        {
            _trainer = new MistakeTrainerView(_history, _trainerCoach, Settings, () =>
            {
                _trainer = null;
                RenderNotebook();
                FocusAnswer();
            });
            _notebook.Children.Clear();
            _notebook.Children.Add(_trainer);
        }));
        foreach (var tag in _history.TagStats()) content.Children.Add(Copy(TagStatText(tag), 13, Sky));
        if (OpenLesson != null)
            foreach (var stat in _history.GrammarRecommendations())
                content.Children.Add(Command(GrammarPresentation.LearnButtonText(stat.Topic), () => OpenLesson(stat.Topic)));
        var groups = WritingHistoryRules.RecentMistakeGroups(_history.Current, 12);
        if (groups.Count == 0) content.Children.Add(Hint("No mistakes yet. Check a sentence to start your notebook."));
        foreach (var group in groups)
            content.Children.Add(Column(Copy(MistakeGroupText(group)), Hint(group.Latest.Explanation)));
        if (_history.Current.Mistakes.Count == 0 && _history.Current.Reviews.Count == 0) return;
        var clear = Command("Clear mistakes", () => { }, "danger");
        clear.Click += (_, _) =>
        {
            if (Equals(clear.Content, "Confirm clear")) _history.Clear();
            else clear.Content = "Confirm clear";
        };
        content.Children.Add(clear);
    }
}
