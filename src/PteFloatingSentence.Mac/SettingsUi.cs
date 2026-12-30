using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace PteFloatingSentence.Mac;

internal static class SettingsUi
{
    internal static readonly IBrush Sky = Brush.Parse("#38BDF8");
    internal static readonly IBrush Subtle = Brush.Parse("#94A3B8");
    internal static readonly IBrush Primary = Brush.Parse("#F8FAFC");
    internal static readonly IBrush Success = Brush.Parse("#5EEAD4");
    internal static readonly IBrush Warning = Brush.Parse("#FCD38D");
    internal static readonly IBrush Error = Brush.Parse("#FCA5A5");

    internal static TextBlock Copy(string? value, double size = 13, IBrush? color = null, bool bold = false) =>
        new() { Text = value, Foreground = color ?? Primary, FontSize = size, TextWrapping = TextWrapping.Wrap,
            FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal, VerticalAlignment = VerticalAlignment.Center };
    internal static TextBlock Heading(string value) => Copy(value, 15, Primary, true);
    internal static TextBlock Hint(string value) => Copy(value, 12, Subtle);
    internal static StackPanel Column(params Control[] children)
    {
        var panel = new StackPanel { Spacing = 9 };
        foreach (var child in children) panel.Children.Add(child);
        return panel;
    }
    internal static WrapPanel Flow(params Control[] children)
    {
        var panel = new WrapPanel { ItemSpacing = 8, LineSpacing = 6 };
        foreach (var child in children) panel.Children.Add(child);
        return panel;
    }
    internal static Grid Pair(Control left, Control right, string columns = "*,Auto")
    {
        var grid = new Grid { ColumnDefinitions = new(columns), ColumnSpacing = 12 };
        Grid.SetColumn(right, 1);
        grid.Children.Add(left);
        grid.Children.Add(right);
        return grid;
    }
    internal static Border PanelCard(Control child, bool highlight = false) => new()
    {
        Background = Brush.Parse(highlight ? "#132841" : "#161F30"),
        BorderBrush = Brush.Parse(highlight ? "#3B82F6" : "#334155"),
        CornerRadius = new(9), BorderThickness = new(1), Padding = new(15, 13), Child = child
    };
    internal static Button Command(string title, Action action, string style = "secondary")
    {
        var button = new Button { Content = title, VerticalAlignment = VerticalAlignment.Center };
        if (style.Length != 0) button.Classes.Add(style);
        button.Click += (_, _) => action();
        return button;
    }
    internal static T Left<T>(T control) where T : Control
    {
        control.HorizontalAlignment = HorizontalAlignment.Left;
        return control;
    }
    /// <summary>Collapses a message line while it has no text, so it leaves no gap.</summary>
    internal static void HideWhenEmpty(TextBlock block)
    {
        block.IsVisible = !string.IsNullOrEmpty(block.Text);
        block.PropertyChanged += (_, e) => { if (e.Property == TextBlock.TextProperty) block.IsVisible = !string.IsNullOrEmpty(block.Text); };
    }
    /// <summary>Runs as soon as the text changes. TextBox.TextChanged is raised later, after loading flags are reset.</summary>
    internal static void OnText(TextBox box, Action action) =>
        box.PropertyChanged += (_, e) => { if (e.Property == TextBox.TextProperty) action(); };
}
