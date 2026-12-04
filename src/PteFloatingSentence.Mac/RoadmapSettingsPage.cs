using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows;

namespace PteFloatingSentence.Mac;

/// <summary>6-stage writing & grammar roadmap.</summary>
public sealed class RoadmapSettingsPage : ScrollViewer
{
    private static readonly IBrush Muted = Brush.Parse("#FF94A3B8");
    private static readonly IBrush Accent = Brush.Parse("#FF38BDF8");
    private static readonly IBrush CardBg = Brush.Parse("#FF161F30");
    private static readonly IBrush CardBorder = Brush.Parse("#FF334155");

    private readonly MacAppController _controller;
    private readonly StackPanel _body = new() { Margin = new Thickness(20), Spacing = 12 };

    public RoadmapSettingsPage(MacAppController controller, Action<SettingsPageId>? navigate = null)
    {
        _controller = controller;
        VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto;
        Content = _body;
        _controller.Changed += (_, _) => Render(navigate);
        Render(navigate);
    }

    private void Render(Action<SettingsPageId>? navigate)
    {
        _body.Children.Clear();
        _body.Children.Add(new TextBlock { Text = "Writing Roadmap", FontSize = 20, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White });
        _body.Children.Add(new TextBlock
        {
            Text = "A 6-stage path from basic sentences to full PTE Writing.",
            FontSize = 12,
            Foreground = Muted
        });

        foreach (var stage in WritingRoadmap.All)
        {
            var stack = new StackPanel { Spacing = 4 };
            stack.Children.Add(new TextBlock { Text = $"Stage {stage.Number}: {stage.Title}", FontWeight = FontWeight.SemiBold, Foreground = Accent });
            stack.Children.Add(new TextBlock { Text = stage.Goal, TextWrapping = TextWrapping.Wrap, Foreground = Brushes.White, FontSize = 13 });
            if (navigate is not null)
            {
                var go = new Button
                {
                    Content = stage.Number >= 5 ? "Open PTE Writing" : "Open Grammar",
                    Classes = { "secondary" },
                    Margin = new Thickness(0, 4, 0, 0)
                };
                go.Click += (_, _) => navigate(stage.Number >= 5 ? SettingsPageId.PteWriting : SettingsPageId.Grammar);
                stack.Children.Add(go);
            }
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
    Ai
}
