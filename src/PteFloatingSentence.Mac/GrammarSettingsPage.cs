using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Input;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows;
using PteFloatingSentence.Windows.Infrastructure;
using static PteFloatingSentence.Mac.SettingsUi;
using static PteFloatingSentence.Windows.GrammarPresentation;

namespace PteFloatingSentence.Mac;

public sealed class GrammarSettingsPage : UserControl, IDisposable
{
    private readonly MacAppController _controller;
    private readonly GrammarLessonLibrary _library;
    private readonly WritingHistoryBook _history;
    private readonly ScrollViewer _scroll = new();
    private readonly TextBox _search = new();
    private readonly StackPanel _results = Column();
    private CancellationTokenSource? _request;
    private GrammarTopic? _topic;
    private GrammarLesson? _lesson;
    private TextBlock? _title;
    private string _loadingNative = MeaningLanguages.Vietnamese;
    internal string? CurrentTopicKey => _topic?.Key;
    public event Action<GrammarTopic>? PracticeRequested;
    public event Action<GrammarTopic>? QuizPassed;

    public GrammarSettingsPage(MacAppController controller, GrammarLessonLibrary library, WritingHistoryBook? history = null)
    {
        _controller = controller;
        _library = library;
        _history = history ?? WritingHistoryBook.InMemory();
        Content = _scroll;
        _search.TextChanged += (_, _) => Filter();
        _search.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            Search();
        };
        AttachedToVisualTree += (_, _) => Reattach();
    }

    private string NativeLanguage => MeaningLanguages.NormalizeNative(_controller.Settings.NativeLanguage);

    // The languages may have changed while another page was shown. Only a saved lesson replaces the open one:
    // changing a setting never asks the AI for a lesson.
    private void Reattach()
    {
        if (_topic == null) { Browse(); return; }
        var language = _controller.Settings.WritingExplanationLanguage;
        var shownNative = _lesson?.NativeLanguage ?? (_request == null ? null : _loadingNative);
        var stale = shownNative != null && shownNative != NativeLanguage || _lesson != null && _lesson.Language != language;
        if (stale && _library.Cached(_topic, language, NativeLanguage) != null) _ = OpenTopicAsync(_topic);
        else if (_title != null) _title.Text = TopicTitle(_topic, NativeLanguage);
    }

    private Button TopicButton(GrammarTopic topic)
    {
        var button = Command(topic.Name, async () => await OpenTopicAsync(topic));
        if (!topic.IsCustom) button.Name = "Topic_" + topic.Key.Replace('-', '_');
        button.Padding = new(10, 7);
        ToolTip.SetTip(button, TopicTitle(topic, NativeLanguage));
        return button;
    }

    private void Search()
    {
        var query = _search.Text?.Trim();
        if (string.IsNullOrEmpty(query)) return;
        var match = GrammarTopics.Search(query).FirstOrDefault() ?? GrammarTopics.Custom(query);
        if (match != null) _ = OpenTopicAsync(match);
    }

    private void Filter()
    {
        _results.Children.Clear();
        var query = _search.Text?.Trim() ?? "";
        _results.IsVisible = query.Length > 0;
        if (!_results.IsVisible) return;
        var matches = GrammarTopics.Search(query);
        _results.Children.Add(Hint(SearchHint(query, matches.Count)));
        var options = Flow();
        foreach (var topic in matches.Take(8)) options.Children.Add(TopicButton(topic));
        if (matches.Count == 0 && GrammarTopics.Custom(query) is { } custom) options.Children.Add(TopicButton(custom));
        _results.Children.Add(options);
    }

    private void Browse()
    {
        _request?.Cancel();
        _topic = null;
        _search.PlaceholderText = SearchPlaceholder(NativeLanguage);
        if (_search.Parent is Panel old) old.Children.Remove(_search);
        if (_results.Parent is Panel previous) previous.Children.Remove(_results);
        Filter();
        var search = PanelCard(Column(Heading("Search a grammar topic"),
            Pair(_search, Command("Learn", Search, "")), _results));
        var weak = Column(Copy("Your weak grammar", 15, Sky, true),
            Hint("From mistakes in your Writing notebook over the last 30 days."));
        var recommendations = _history.GrammarRecommendations();
        if (recommendations.Count == 0)
            weak.Children.Add(Copy("No repeated grammar mistakes yet. Check a few sentences to see which topics need practice."));
        foreach (var stat in recommendations)
            weak.Children.Add(Pair(Column(Copy(stat.Topic.Name, bold: true), Hint(StatLine(stat))), TopicButton(stat.Topic)));
        var body = Column(search, PanelCard(weak, true), Heading("All topics"));
        body.Spacing = 14;
        foreach (var category in GrammarTopics.All.GroupBy(t => t.Category))
        {
            var topics = Flow();
            foreach (var topic in category) topics.Children.Add(TopicButton(topic));
            body.Children.Add(PanelCard(Column(Copy(GrammarTopics.CategoryLabel(category.Key, NativeLanguage), 14, Sky, true), topics)));
        }
        _scroll.Content = body;
        _scroll.Offset = default;
    }

    public async Task OpenTopicAsync(GrammarTopic topic, bool refresh = false)
    {
        _request?.Cancel();
        using var request = _request = new();
        _topic = topic;
        _lesson = null;
        var language = _controller.Settings.WritingExplanationLanguage;
        var native = _loadingNative = NativeLanguage;
        var stat = _history.StatFor(topic);
        _title = Copy(TopicTitle(topic, native), 18, Primary, true);
        var rewrite = Command("Rewrite lesson", async () => await OpenTopicAsync(topic, true));
        var body = Column(Pair(Command("← All topics", Browse), rewrite),
            Pair(_title, Copy(StatusLabel(stat.Status), 12, Brush.Parse(StatusColor(stat.Status)), true)),
            Hint(StatLine(stat)));
        body.Spacing = 12;
        var status = Copy(LoadingText, 13, Sky);
        body.Children.Add(status);
        _scroll.Content = body;
        _scroll.Offset = default;
        // A click while the lesson loads would cancel it and pay for another one.
        rewrite.IsEnabled = false;
        try
        {
            var lesson = await _library.GetAsync(topic, language, refresh, request.Token, native);
            if (request.IsCancellationRequested) return;
            body.Children.Remove(status);
            RenderLesson(body, topic, lesson);
        }
        catch (Exception) when (request.IsCancellationRequested) { }
        catch (Exception ex)
        {
            status.Foreground = Error;
            status.Text = ex.Message;
            body.Children.Add(Command("Retry", async () => await OpenTopicAsync(topic, refresh)));
        }
        finally
        {
            rewrite.IsEnabled = true;
            if (_request == request) _request = null;
        }
    }

    private void RenderLesson(StackPanel body, GrammarTopic topic, GrammarLesson lesson)
    {
        _lesson = lesson;
        var lang = lesson.BuiltInText;
        void Section(string title, IEnumerable<Control> rows, bool highlight = false)
        {
            var section = Column(Copy(title, 14, Sky, true));
            foreach (var row in rows) section.Children.Add(row);
            if (section.Children.Count > 1) body.Children.Add(PanelCard(section, highlight));
        }
        Section(EssenceHeading(lang), [Copy(lesson.Essence, 15)], true);
        Section(FormHeading(lang), lesson.Form.Select(f => Column(Copy($"{f.Label}   {f.Pattern}", bold: true), Hint(f.Example))));
        Section(UsesHeading(lang), lesson.Uses.Select(u => Column(Copy(u.Title, bold: true), Copy(u.Explanation), Hint(u.Example))));
        if (lesson.SignalWords.Count > 0) Section(SignalHeading(lang), [Copy(string.Join("  ·  ", lesson.SignalWords))]);
        if (!string.IsNullOrWhiteSpace(lesson.Contrast)) Section(ContrastHeading(lang), [Copy(lesson.Contrast)]);
        Section(CommonMistakesHeading(lang), lesson.CommonMistakes.Select(m => Column(Copy(m.Wrong, 13, Error), Copy(m.Right, 13, Success), Hint(m.Why))));
        var own = _history.MistakesFor(topic.Key, 5);
        Section(YourMistakesHeading(lang), own.Count == 0 ? [Hint(NoOwnMistakesText(lang))] :
            own.Select(m => Column(Copy($"{m.Latest.Original} → {m.Latest.Suggestion}"), Hint(m.Latest.Explanation))));
        Section(ExamplesHeading(lang), lesson.Examples.Select(e => Column(Copy(e.English), Hint(e.Vietnamese))));
        var quiz = Column();
        if (lesson.Quiz.Count > 0)
        {
            body.Children.Add(PanelCard(quiz));
            RenderQuiz(quiz, topic, lesson, 0, 0);
        }
        if (PracticeRequested != null)
            body.Children.Add(PanelCard(Pair(Heading("Ready? Use it in real sentences."),
                Command(PracticeButtonText(lang), () => PracticeRequested(topic), "")), true));
    }

    private void RenderQuiz(StackPanel host, GrammarTopic topic, GrammarLesson lesson, int index, int correct)
    {
        host.Children.Clear();
        var count = lesson.Quiz.Count;
        if (index == count)
        {
            _history.RecordQuiz(topic.Key, correct, count);
            host.Children.Add(Copy(QuizSummary(correct, count, lesson.BuiltInText), 14, Success, true));
            host.Children.Add(Command(QuizRetryText(lesson.BuiltInText), () => RenderQuiz(host, topic, lesson, 0, 0)));
            if (new GrammarQuizResult(_history.Now, topic.Key, correct, count).IsPass) QuizPassed?.Invoke(topic);
            return;
        }
        var question = lesson.Quiz[index];
        host.Children.Add(Heading($"{QuizHeading(lesson.BuiltInText)} · {index + 1} / {count}"));
        host.Children.Add(Copy(question.Question, 14));
        var feedback = Copy("");
        int selected = -1;
        var choices = Column();
        var next = Command(index + 1 == count ? "Finish" : "Next", () => RenderQuiz(host, topic, lesson, index + 1, correct));
        next.IsEnabled = false;
        var check = new Button { Content = "Check", IsEnabled = false };
        check.Click += (_, _) =>
        {
            if (selected < 0 || next.IsEnabled) return;
            var ok = selected == question.AnswerIndex;
            if (ok) correct++;
            feedback.Text = (ok ? "Correct! " : $"Answer: {question.Options[question.AnswerIndex]}. ") + question.Explanation;
            feedback.Foreground = ok ? Success : Error;
            check.IsEnabled = false;
            choices.IsEnabled = false;
            next.IsEnabled = true;
        };
        for (var i = 0; i < question.Options.Count; i++)
        {
            var option = i;
            var radio = new RadioButton { Content = Copy(question.Options[i]), HorizontalAlignment = HorizontalAlignment.Stretch };
            radio.IsCheckedChanged += (_, _) => { if (radio.IsChecked == true) { selected = option; check.IsEnabled = true; } };
            choices.Children.Add(radio);
        }
        host.Children.Add(choices);
        host.Children.Add(Flow(check, next));
        host.Children.Add(feedback);
    }

    public void Dispose() => _request?.Cancel();
}
