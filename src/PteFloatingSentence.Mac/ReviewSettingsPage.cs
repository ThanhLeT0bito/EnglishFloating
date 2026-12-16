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

    private readonly MacAppController _controller;
    private readonly WritingHistoryBook _history;
    private readonly StackPanel _progress = new() { Spacing = 10 };
    private readonly StackPanel _mistakes = new() { Spacing = 10 };
    private readonly TextBlock _overview = Text("", 14, Accent, true);
    private readonly TextBlock _counts = Text("", 13);
    private readonly TextBlock _historyCaption = Text("", 13, Muted);

    public ReviewSettingsPage(MacAppController controller, WritingHistoryBook history)
    {
        _controller = controller;
        _history = history;
        var summary = Card(new StackPanel { Spacing = 7, Children = { _overview, _counts } });
        summary.Background = Brush.Parse("#2638BDF8");
        summary.BorderBrush = Brush.Parse("#568DCA");
        Content = new TabControl
        {
            Items =
            {
                Tab("Progress", summary, _progress),
                Tab("Writing Mistakes", _historyCaption, _mistakes)
            },
            SelectedIndex = 0
        };
        AttachedToVisualTree += (_, _) =>
        {
            _controller.Changed += UpdateProgress;
            _history.Changed += UpdateMistakes;
            UpdateProgress(null, EventArgs.Empty);
            UpdateMistakes();
        };
        DetachedFromVisualTree += (_, _) =>
        {
            _controller.Changed -= UpdateProgress;
            _history.Changed -= UpdateMistakes;
        };
    }

    private static TabItem Tab(string title, Control header, StackPanel rows)
    {
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = rows
        };
        Grid.SetRow(scroll, 1);
        return new TabItem
        {
            Header = title,
            FontSize = 14,
            FontWeight = FontWeight.SemiBold,
            Padding = new Thickness(12, 9),
            Content = new Grid
            {
                RowDefinitions = new RowDefinitions("Auto,*"), RowSpacing = 14, Margin = new Thickness(0, 12, 0, 0),
                Children = { header, scroll }
            }
        };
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

    private void UpdateProgress(object? sender, EventArgs args)
    {
        var model = new ReviewViewModel(_controller.Settings);
        _progress.Children.Clear();
        _counts.IsVisible = model.HasData;
        if (!model.HasData)
        {
            _overview.Text = "No study progress yet";
            _progress.Children.Add(Text(model.EmptyStateMessage, 13, Muted));
            return;
        }

        var lists = model.Summaries;
        var completed = lists.Sum(s => s.CompletedSentenceCount);
        var total = lists.Sum(s => s.TotalSentenceCount);
        _overview.Text = $"{completed} of {total} sentences completed";
        _counts.Text = $"Vocabulary: {lists.Sum(s => s.VocabularyCount)}   ·   Pending or failed: {lists.Sum(s => s.PendingOrFailedCount)}";
        foreach (var list in lists)
        {
            var stats = Text("", 12, Muted);
            stats.Inlines!.Add(new Run("Sentences: "));
            stats.Inlines.Add(Highlight(list.CompletedSentenceCount.ToString(), Mint));
            stats.Inlines.Add(new Run($" / {list.TotalSentenceCount}   ·   Vocabulary: "));
            stats.Inlines.Add(Highlight(list.VocabularyCount.ToString(), Accent));
            stats.Inlines.Add(new Run($" ({list.PendingOrFailedCount} pending/failed)"));
            _progress.Children.Add(Card(new StackPanel
            {
                Spacing = 7, Children = { Text(list.ListName, 14, bold: true), stats }
            }));
        }
    }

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
