using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using PteFloatingSentence.Core;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using UserControl = System.Windows.Controls.UserControl;

namespace PteFloatingSentence.Windows;

/// <summary>
/// The one renderer of a PTE Writing review, used by the Write tab and by each attempt in the History tab. It draws
/// the sections of <see cref="PteReviewView"/> in order — score header, mistakes to fix, your sentences, tense guide,
/// how to organize it, your text improved, model answer (folded) — and leaves out a section that has no data.
/// It registers no event handlers: setting <see cref="Review"/> rebuilds the child controls, and the old ones are
/// dropped with the panel's children.
/// </summary>
public sealed class PteReviewPanel : UserControl
{
    public static readonly DependencyProperty ReviewProperty = DependencyProperty.Register(
        nameof(Review), typeof(PteReviewView), typeof(PteReviewPanel), new PropertyMetadata(null, OnReviewChanged));

    private static readonly Brush Text = Frozen("#FFE2E8F0");
    private static readonly Brush Muted = Frozen("#FF94A3B8");
    private static readonly Brush Card = Frozen("#FF111827");
    private static readonly Brush Chip = Frozen("#FF1E293B");
    private static readonly Brush Border = Frozen("#FF334155");
    private static readonly Brush Red = Frozen("#FFF87171");
    private static readonly Brush RedBack = Frozen("#33F87171");
    private static readonly Brush MutedBack = Frozen("#3394A3B8");
    private static readonly Brush Green = Frozen("#FF4ADE80");
    private static readonly Brush Amber = Frozen("#FFFBBF24");

    private readonly StackPanel _root = new();

    public PteReviewPanel()
    {
        Content = _root;
        Foreground = Text;
    }

    /// <summary>The review to show; null shows nothing.</summary>
    public PteReviewView? Review
    {
        get => (PteReviewView?)GetValue(ReviewProperty);
        set => SetValue(ReviewProperty, value);
    }

    /// <summary>The section headers currently shown, in order (for tests and diagnostics).</summary>
    public IReadOnlyList<string> SectionTitles =>
        _root.Children.OfType<FrameworkElement>()
            .Select(child => child.Tag as string)
            .Where(tag => tag is not null)
            .Cast<string>()
            .ToList();

    private static void OnReviewChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((PteReviewPanel)d).Render((PteReviewView?)e.NewValue);

    private void Render(PteReviewView? view)
    {
        _root.Children.Clear();
        if (view is null)
            return;

        AddScoreHeader(view);
        if (view.MistakeGroups.Count > 0)
            AddSection(view.MistakesHeader, Mistakes(view.MistakeGroups));
        if (view.Sentences.Count > 0)
            AddSection("Your sentences", Sentences(view.Sentences));
        if (view.Tenses.Count > 0)
            AddSection("Tense guide", Tenses(view.Tenses));
        if (view.Plan.Count > 0 || view.StructureComment.Length > 0)
            AddSection("How to organize it", Plan(view.StructureComment, view.Plan));
        if (view.ImprovedText.Length > 0)
            AddSection("Your text, improved", Improved(view.ImprovedText));
        if (view.ModelAnswer.Length > 0)
            AddModelAnswer(view.ModelAnswer);
    }

    private void AddScoreHeader(PteReviewView view)
    {
        var header = new StackPanel { Tag = "Score" };
        header.Children.Add(new TextBlock { Text = view.Score, FontSize = 22, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap });
        if (view.Comment.Length > 0)
            header.Children.Add(Wrapped(view.Comment, Text, new Thickness(0, 4, 0, 0)));
        var chips = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        foreach (var criterion in view.Criteria)
        {
            var content = new StackPanel();
            content.Children.Add(new TextBlock { Text = criterion.Label, FontSize = 11, Foreground = Muted });
            content.Children.Add(new TextBlock { Text = criterion.Value, FontSize = 14, FontWeight = FontWeights.SemiBold });
            chips.Children.Add(new System.Windows.Controls.Border
            {
                Background = Chip,
                BorderBrush = Border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 5, 10, 5),
                Margin = new Thickness(0, 0, 8, 8),
                Child = content
            });
        }

        if (chips.Children.Count > 0)
            header.Children.Add(chips);
        if (view.CapWarning.Length > 0)
            header.Children.Add(Wrapped(view.CapWarning, Amber, new Thickness(0, 2, 0, 0)));
        _root.Children.Add(header);
    }

    private void AddSection(string title, UIElement body)
    {
        var section = new StackPanel { Tag = title, Margin = new Thickness(0, 18, 0, 0) };
        section.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 15,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 8),
            TextWrapping = TextWrapping.Wrap
        });
        section.Children.Add(body);
        _root.Children.Add(section);
    }

    private static UIElement Mistakes(IReadOnlyList<PteMistakeGroup> groups)
    {
        var panel = new StackPanel();
        foreach (var group in groups)
        {
            panel.Children.Add(new TextBlock
            {
                Text = group.Label,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = Muted,
                Margin = new Thickness(0, 4, 0, 4)
            });
            foreach (var item in group.Items)
                panel.Children.Add(MistakeRow(item, group.Muted));
        }

        return panel;
    }

    private static UIElement MistakeRow(PteMistakeRow item, bool muted)
    {
        var fix = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 13.5 };
        if (item.Original.Length > 0)
            fix.Inlines.Add(new Run(muted ? $"\"{item.Original}\"" : item.Original) { Foreground = muted ? Muted : Red, TextDecorations = TextDecorations.Strikethrough });
        else
            fix.Inlines.Add(new Run("(missing)") { Foreground = Muted, FontStyle = FontStyles.Italic });
        fix.Inlines.Add(new Run("  →  ") { Foreground = Muted });
        fix.Inlines.Add(new Run(item.Suggestion.Length == 0 ? "(remove)" : muted ? $"\"{item.Suggestion}\"" : item.Suggestion)
        {
            Foreground = muted ? Muted : Green,
            FontWeight = FontWeights.SemiBold
        });

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(fix);
        var sentence = new TextBlock { Text = item.SentenceLabel, FontSize = 11, Foreground = Muted, Margin = new Thickness(12, 2, 0, 0) };
        Grid.SetColumn(sentence, 1);
        grid.Children.Add(sentence);

        var content = new StackPanel();
        content.Children.Add(grid);
        if (item.Explanation.Length > 0)
            content.Children.Add(Wrapped(item.Explanation, Muted, new Thickness(0, 3, 0, 0), 12.5));
        return CardBorder(content, new Thickness(0, 0, 0, 6), muted ? 0.75 : 1);
    }

    private static UIElement Sentences(IReadOnlyList<PteSentenceView> sentences)
    {
        var panel = new StackPanel();
        foreach (var sentence in sentences)
        {
            var grid = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.Children.Add(new TextBlock { Text = $"{sentence.Number}.", Foreground = Muted, FontSize = 13.5 });

            var text = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 13.5 };
            foreach (var segment in sentence.Segments)
            {
                var run = new Run(segment.Text);
                if (segment.IsMistake)
                {
                    run.Background = segment.Muted ? MutedBack : RedBack;
                    run.TextDecorations = TextDecorations.Underline;
                    run.ToolTip = segment.Tooltip;
                }

                text.Inlines.Add(run);
            }

            if (sentence.IsCorrect)
                text.Inlines.Add(new Run("  ✓") { Foreground = Green, FontWeight = FontWeights.Bold });

            var body = new StackPanel();
            body.Children.Add(text);
            if (sentence.Corrected.Length > 0)
                body.Children.Add(Wrapped("→ " + sentence.Corrected, Green, new Thickness(0, 3, 0, 0), 13.5));
            Grid.SetColumn(body, 1);
            grid.Children.Add(body);
            panel.Children.Add(grid);
        }

        return panel;
    }

    private static UIElement Tenses(IReadOnlyList<PteTenseRow> rows)
    {
        var panel = new StackPanel();
        foreach (var row in rows)
        {
            var grid = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.Children.Add(new TextBlock { Text = row.Ok ? "✓" : "✗", Foreground = row.Ok ? Green : Red, FontWeight = FontWeights.Bold, FontSize = 13.5 });
            var body = new StackPanel();
            body.Children.Add(Wrapped(row.Text, Text, new Thickness(0), 13.5));
            if (row.Used.Length > 0)
                body.Children.Add(Wrapped(row.Used, Red, new Thickness(0, 2, 0, 0), 12.5));
            Grid.SetColumn(body, 1);
            grid.Children.Add(body);
            panel.Children.Add(grid);
        }

        return panel;
    }

    private static UIElement Plan(string comment, IReadOnlyList<PtePlanRow> steps)
    {
        var panel = new StackPanel();
        if (comment.Length > 0)
            panel.Children.Add(Wrapped(comment, Text, new Thickness(0, 0, 0, 10), 13.5));
        foreach (var step in steps)
        {
            var status = Frozen(PteWritingPresentation.PlanStatusColor(step.Status));
            var content = new StackPanel();
            content.Children.Add(new TextBlock
            {
                Text = $"{step.Number}. {step.Step}",
                FontWeight = FontWeights.SemiBold,
                FontSize = 13.5,
                TextWrapping = TextWrapping.Wrap
            });
            content.Children.Add(Wrapped(step.Says, Text, new Thickness(0, 3, 0, 0), 13));
            if (step.Tense.Length > 0)
                content.Children.Add(Wrapped("Tense: " + step.Tense, Muted, new Thickness(0, 3, 0, 0), 12.5));
            if (step.Example.Length > 0)
            {
                var example = Wrapped("e.g. " + step.Example, Muted, new Thickness(0, 2, 0, 0), 12.5);
                example.FontStyle = FontStyles.Italic;
                content.Children.Add(example);
            }

            var learner = Wrapped(step.LearnerText, status, new Thickness(0, 5, 0, 0), 12.5);
            learner.FontWeight = FontWeights.SemiBold;
            content.Children.Add(learner);

            panel.Children.Add(new System.Windows.Controls.Border
            {
                Background = Card,
                BorderBrush = status,
                BorderThickness = new Thickness(3, 0, 0, 0),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 0, 6),
                Child = content
            });
        }

        return panel;
    }

    private static UIElement Improved(string text)
    {
        var panel = new StackPanel();
        panel.Children.Add(Wrapped("Your ideas, corrected and reorganized", Muted, new Thickness(0, -4, 0, 6), 12));
        panel.Children.Add(CardBorder(Wrapped(text, Text, new Thickness(0), 13.5), new Thickness(0), 1, Green));
        return panel;
    }

    private void AddModelAnswer(string text)
    {
        var expander = new Expander
        {
            Tag = "Model answer",
            Header = new TextBlock { Text = "Model answer", FontSize = 15, FontWeight = FontWeights.SemiBold },
            IsExpanded = false,
            Margin = new Thickness(0, 18, 0, 0),
            Foreground = Text,
            Content = CardBorder(Wrapped(text, Text, new Thickness(0), 13.5), new Thickness(0, 8, 0, 0), 1)
        };
        _root.Children.Add(expander);
    }

    private static TextBlock Wrapped(string text, Brush foreground, Thickness margin, double fontSize = 13.5) =>
        new() { Text = text, Foreground = foreground, Margin = margin, FontSize = fontSize, TextWrapping = TextWrapping.Wrap };

    private static System.Windows.Controls.Border CardBorder(UIElement child, Thickness margin, double opacity, Brush? border = null) => new()
    {
        Background = Card,
        BorderBrush = border ?? Border,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(6),
        Padding = new Thickness(12, 8, 12, 8),
        Margin = margin,
        Opacity = opacity,
        Child = child
    };

    private static SolidColorBrush Frozen(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}
