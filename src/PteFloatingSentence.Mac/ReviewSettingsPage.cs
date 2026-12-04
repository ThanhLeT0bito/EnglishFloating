using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Mac;

/// <summary>Review saved writing mistakes and history.</summary>
public sealed class ReviewSettingsPage : ScrollViewer
{
    private static readonly IBrush Muted = Brush.Parse("#FF94A3B8");
    private static readonly IBrush Accent = Brush.Parse("#FF38BDF8");
    private static readonly IBrush CardBg = Brush.Parse("#FF161F30");
    private static readonly IBrush CardBorder = Brush.Parse("#FF334155");

    private readonly WritingHistoryBook _history;
    private readonly StackPanel _body = new() { Margin = new Thickness(20), Spacing = 10 };

    public ReviewSettingsPage(WritingHistoryBook history)
    {
        _history = history;
        _history.Changed += () => Dispatcher.UIThread.Post(Render);
        VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto;
        Content = _body;
        Render();
    }

    private void Render()
    {
        _body.Children.Clear();
        _body.Children.Add(new TextBlock { Text = "Writing Review & Mistakes", FontSize = 20, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White });
        var issues = _history.Current.Mistakes;
        if (issues.Count == 0)
        {
            _body.Children.Add(new TextBlock { Text = "No recorded writing mistakes yet. Complete a PTE Writing check to record mistakes here.", Foreground = Muted, TextWrapping = TextWrapping.Wrap });
            return;
        }

        foreach (var issue in issues.Reverse().Take(50))
        {
            var stack = new StackPanel { Spacing = 4 };
            stack.Children.Add(new TextBlock { Text = $"{issue.Tag} · {issue.At:yyyy-MM-dd}", FontWeight = FontWeight.SemiBold, Foreground = Accent, FontSize = 12 });
            stack.Children.Add(new TextBlock { Text = $"{issue.Original} → {issue.Suggestion}", TextWrapping = TextWrapping.Wrap, Foreground = Brushes.White, FontSize = 13 });
            if (!string.IsNullOrWhiteSpace(issue.Explanation))
                stack.Children.Add(new TextBlock { Text = issue.Explanation, TextWrapping = TextWrapping.Wrap, Foreground = Muted, FontSize = 12 });
            _body.Children.Add(new Border
            {
                Background = CardBg,
                BorderBrush = CardBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12),
                Child = stack
            });
        }
    }
}
