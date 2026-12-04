using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Mac;

/// <summary>Grammar lessons and quick quizzes.</summary>
public sealed class GrammarSettingsPage : DockPanel, IDisposable
{
    private static readonly IBrush Muted = Brush.Parse("#FF94A3B8");
    private static readonly IBrush Accent = Brush.Parse("#FF38BDF8");
    private static readonly IBrush CardBg = Brush.Parse("#FF161F30");
    private static readonly IBrush CardBorder = Brush.Parse("#FF334155");
    private static readonly IBrush ErrorBrush = Brush.Parse("#FFFCA5A5");

    private readonly MacAppController _controller;
    private readonly GrammarLessonLibrary _library;
    private readonly StackPanel _topicsPanel = new() { Spacing = 8 };
    private readonly StackPanel _lessonPanel = new() { Spacing = 10 };
    private readonly TextBlock _statusText = new() { TextWrapping = TextWrapping.Wrap, Foreground = Accent };
    private CancellationTokenSource? _cts;
    private GrammarLesson? _currentLesson;
    private int _quizIndex;
    private int _quizCorrect;
    private int? _selectedOption;

    public GrammarSettingsPage(MacAppController controller, GrammarLessonLibrary library)
    {
        _controller = controller;
        _library = library;

        Margin = new Thickness(20);
        var header = new StackPanel { Spacing = 4, Margin = new Thickness(0, 0, 0, 12) };
        header.Children.Add(new TextBlock { Text = "Grammar", FontSize = 20, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White });
        header.Children.Add(new TextBlock { Text = "Study core grammar rules and practice with short quizzes.", FontSize = 12, Foreground = Muted });
        header.Children.Add(_statusText);
        SetDock(header, Dock.Top);
        Children.Add(header);

        var split = new Grid { ColumnDefinitions = new ColumnDefinitions("260,16,*") };
        var leftScroll = new ScrollViewer { Content = _topicsPanel, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
        var rightScroll = new ScrollViewer { Content = _lessonPanel, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
        split.Children.Add(leftScroll);
        Grid.SetColumn(rightScroll, 2);
        split.Children.Add(rightScroll);
        Children.Add(split);

        RenderTopics();
    }

    private void RenderTopics()
    {
        _topicsPanel.Children.Clear();
        foreach (var topic in GrammarTopics.All)
        {
            var btn = new Button
            {
                Content = topic.Name,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Classes = { "secondary" }
            };
            btn.Click += async (_, _) => await OpenTopicAsync(topic);
            _topicsPanel.Children.Add(btn);
        }
    }

    private async Task OpenTopicAsync(GrammarTopic topic)
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        var token = _cts.Token;

        _statusText.Foreground = Accent;
        _statusText.Text = $"Loading lesson for {topic.Name}…";
        try
        {
            var lesson = await _library.GetAsync(topic, _controller.Settings.WritingExplanationLanguage, refresh: false, token);
            if (token.IsCancellationRequested) return;
            _statusText.Text = string.Empty;
            _currentLesson = lesson;
            _quizIndex = 0;
            _quizCorrect = 0;
            _selectedOption = null;
            RenderLesson();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (token.IsCancellationRequested) return;
            _statusText.Foreground = ErrorBrush;
            _statusText.Text = ex.Message;
        }
    }

    private void RenderLesson()
    {
        _lessonPanel.Children.Clear();
        if (_currentLesson is not { } lesson)
        {
            _lessonPanel.Children.Add(new TextBlock { Text = "Select a grammar topic on the left.", Foreground = Muted });
            return;
        }

        _lessonPanel.Children.Add(new TextBlock { Text = lesson.Title, FontSize = 18, FontWeight = FontWeight.Bold, Foreground = Accent });
        if (!string.IsNullOrWhiteSpace(lesson.Essence))
            _lessonPanel.Children.Add(Card(new TextBlock { Text = lesson.Essence, TextWrapping = TextWrapping.Wrap, Foreground = Brushes.White }));

        if (lesson.Examples.Count > 0)
        {
            var exStack = new StackPanel { Spacing = 4 };
            exStack.Children.Add(new TextBlock { Text = "Examples", FontWeight = FontWeight.SemiBold, Foreground = Accent });
            foreach (var ex in lesson.Examples)
                exStack.Children.Add(new TextBlock { Text = $"• {ex.English} — {ex.Vietnamese}", TextWrapping = TextWrapping.Wrap, Foreground = Brush.Parse("#FFE2E8F0"), FontSize = 13 });
            _lessonPanel.Children.Add(Card(exStack));
        }

        if (lesson.Quiz.Count > 0)
            _lessonPanel.Children.Add(BuildQuizCard(lesson.Quiz));
    }

    private Control BuildQuizCard(IReadOnlyList<GrammarQuizItem> quiz)
    {
        var stack = new StackPanel { Spacing = 8 };
        if (_quizIndex >= quiz.Count)
        {
            stack.Children.Add(new TextBlock { Text = $"Completed! Score: {_quizCorrect} / {quiz.Count}", FontSize = 15, FontWeight = FontWeight.Bold, Foreground = Brush.Parse("#FF34D399") });
            var restart = new Button { Content = "Practice again" };
            restart.Click += (_, _) => { _quizIndex = 0; _quizCorrect = 0; _selectedOption = null; RenderLesson(); };
            stack.Children.Add(restart);
            return Card(stack);
        }

        var q = quiz[_quizIndex];
        stack.Children.Add(new TextBlock { Text = $"Quiz ({_quizIndex + 1} / {quiz.Count})", FontWeight = FontWeight.SemiBold, Foreground = Accent });
        stack.Children.Add(new TextBlock { Text = q.Question, TextWrapping = TextWrapping.Wrap, Foreground = Brushes.White, FontSize = 14 });
        for (var i = 0; i < q.Options.Count; i++)
        {
            var idx = i;
            var radio = new RadioButton { Content = q.Options[i], GroupName = "grammar-opt", IsChecked = _selectedOption == idx };
            radio.IsCheckedChanged += (_, _) => { if (radio.IsChecked == true) _selectedOption = idx; };
            stack.Children.Add(radio);
        }

        var feedback = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12 };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var check = new Button { Content = "Check" };
        check.Click += (_, _) =>
        {
            if (_selectedOption is null) return;
            var ok = _selectedOption == q.AnswerIndex;
            if (ok) _quizCorrect++;
            feedback.Foreground = ok ? Brush.Parse("#FF34D399") : ErrorBrush;
            var right = q.AnswerIndex >= 0 && q.AnswerIndex < q.Options.Count ? q.Options[q.AnswerIndex] : string.Empty;
            feedback.Text = ok ? $"Correct! {q.Explanation}" : $"Answer: {right}. {q.Explanation}";
            check.IsEnabled = false;
        };
        var next = new Button { Content = "Next", Classes = { "secondary" } };
        next.Click += (_, _) =>
        {
            _quizIndex++;
            _selectedOption = null;
            RenderLesson();
        };
        row.Children.Add(check);
        row.Children.Add(next);
        stack.Children.Add(row);
        stack.Children.Add(feedback);
        return Card(stack);
    }

    private static Border Card(Control child) => new()
    {
        Background = CardBg,
        BorderBrush = CardBorder,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(8),
        Padding = new Thickness(12),
        Child = child
    };

    public void Dispose()
    {
        _cts?.Cancel();
        _cts?.Dispose();
    }
}
