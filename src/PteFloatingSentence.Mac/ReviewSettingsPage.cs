using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Mac;

public sealed class ReviewSettingsPage : UserControl
{
    private const int MistakeLimit = 50;
    private static readonly IBrush Muted = Brush.Parse("#94A3B8");
    private static readonly IBrush Accent = Brush.Parse("#38BDF8");
    private static readonly IBrush Mint = Brush.Parse("#5EEAD4");
    private static readonly IBrush Rose = Brush.Parse("#FDA4AF");
    private static readonly IBrush CardBg = Brush.Parse("#161F30");
    private static readonly IBrush CardBorder = Brush.Parse("#334155");

    private readonly WritingHistoryBook _history;
    private readonly StackPanel _mistakes = new() { Spacing = 10 };
    private readonly TextBlock _historyCaption = Text("", 13, Muted);

    public ReviewSettingsPage(WritingHistoryBook history, IWritingCoach? coach = null,
        Func<AppSettings>? settings = null, Action? openWriting = null)
    {
        _history = history;
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = _mistakes
        };
        Grid.SetRow(scroll, 1);
        var practise = new Button { Content = "Practise mistakes" };
        var notebook = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*"), RowSpacing = 14,
            Children = { SettingsUi.Column(_historyCaption, practise), scroll }
        };
        Content = notebook;
        practise.Click += (_, _) =>
        {
            Content = new ScrollViewer
            {
                Content = new MistakeTrainerView(history, coach, settings?.Invoke(), () =>
                {
                    Content = notebook;
                    openWriting?.Invoke();
                })
            };
        };

        AttachedToVisualTree += (_, _) =>
        {
            _history.Changed += UpdateMistakes;
            UpdateMistakes();
        };
        DetachedFromVisualTree += (_, _) => _history.Changed -= UpdateMistakes;
    }

    private static TextBlock Text(string value, double size, IBrush? color = null, bool bold = false) => new()
    {
        Text = value, FontSize = size, Foreground = color ?? Brush.Parse("#F8FAFC"),
        FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal, TextWrapping = TextWrapping.Wrap
    };

    private static Border Card(Control child) => new()
    {
        Background = CardBg, BorderBrush = CardBorder, BorderThickness = new Thickness(1),
        Padding = new Thickness(14, 12), CornerRadius = new CornerRadius(8), Child = child
    };

    private static Run Highlight(string text, IBrush color) =>
        new(text) { Foreground = color, FontWeight = FontWeight.SemiBold };

    private void UpdateMistakes()
    {
        _mistakes.Children.Clear();
        var issues = _history.Current.Mistakes;
        _historyCaption.Text = issues.Count switch
        {
            0 => "No recorded writing mistakes yet. Complete a PTE Writing check to record mistakes here.",
            1 => "1 recorded mistake",
            > MistakeLimit => $"Showing the {MistakeLimit} most recent mistakes out of {issues.Count}",
            _ => $"{issues.Count} recorded mistakes · Newest first"
        };

        foreach (var issue in issues.Reverse().Take(MistakeLimit))
        {
            var date = Text(issue.At.ToString("yyyy-MM-dd"), 12, Muted);
            Grid.SetColumn(date, 1);
            var heading = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12 };
            heading.Children.Add(Text(WritingSkillTags.Label(issue.Tag), 13, Accent, true));
            heading.Children.Add(date);
            var edit = Text("", 14, Muted);
            if (!string.IsNullOrWhiteSpace(issue.Original))
                edit.Inlines!.Add(Highlight(issue.Original, Rose));
            if (!string.IsNullOrWhiteSpace(issue.Suggestion))
            {
                if (edit.Inlines!.Count > 0) edit.Inlines.Add(new Run("   →   "));
                edit.Inlines.Add(Highlight(issue.Suggestion, Mint));
            }
            var stack = new StackPanel { Spacing = 7, Children = { heading, edit } };
            if (!string.IsNullOrWhiteSpace(issue.Explanation))
                stack.Children.Add(Text(issue.Explanation, 13, Muted));
            _mistakes.Children.Add(Card(stack));
        }
    }
}
