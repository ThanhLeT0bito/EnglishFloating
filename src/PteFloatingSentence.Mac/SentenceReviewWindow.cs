using Avalonia.Controls;
using Avalonia.Layout;
using PteFloatingSentence.Core;

namespace PteFloatingSentence.Mac;

public sealed class SentenceReviewWindow : Window
{
    private readonly TextBox _groups = new() { AcceptsReturn = true, TextWrapping = Avalonia.Media.TextWrapping.Wrap, MinHeight = 110 };
    private readonly TextBlock _preview = new() { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private readonly TextBlock _error = new() { TextWrapping = Avalonia.Media.TextWrapping.Wrap, Foreground = Avalonia.Media.Brushes.IndianRed };
    private readonly Button _confirm = new() { Content = "Confirm & add" };
    private readonly Button _retry = new() { Content = "Retry", IsVisible = false };
    private bool _loading;
    public event Action? RetryRequested;

    public SentenceReviewWindow(string original, IReadOnlyList<string> proposal)
    {
        Title = "Review AI suggestion";
        Width = 590;
        Height = 380;
        MinWidth = 430;
        var content = new StackPanel { Margin = new Avalonia.Thickness(18), Spacing = 10 };
        content.Children.Add(new TextBlock { Text = "Original: " + original, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
        content.Children.Add(new TextBlock { Text = "Edit reading groups (one per line), then confirm:" });
        _groups.Text = string.Join(Environment.NewLine, proposal);
        _groups.TextChanged += (_, _) => RenderPreview();
        content.Children.Add(_groups);
        content.Children.Add(new TextBlock { Text = "Floating preview:" });
        content.Children.Add(_preview);
        content.Children.Add(_error);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = new Button { Content = "Cancel" };
        cancel.Click += (_, _) => Close(null);
        _confirm.Click += (_, _) =>
        {
            var parsed = SentencePhrasing.ParseGroups(_groups.Text);
            if (!parsed.Validation.IsValid)
            {
                _error.Text = parsed.Validation.Error;
                return;
            }
            Close(_groups.Text);
        };
        _retry.Click += (_, _) =>
        {
            if (_loading) return;
            SetLoading();
            RetryRequested?.Invoke();
        };
        buttons.Children.Add(_retry);
        buttons.Children.Add(cancel);
        buttons.Children.Add(_confirm);
        content.Children.Add(buttons);
        Content = new ScrollViewer { Content = content };
        RenderPreview();
    }

    public void SetLoading()
    {
        _loading = true;
        _retry.IsVisible = false;
        _groups.IsEnabled = false;
        _confirm.IsEnabled = false;
        _preview.Text = string.Empty;
        _error.Text = "Checking spelling and finding natural reading groups…";
    }

    public void SetProposal(IReadOnlyList<string> groups)
    {
        _loading = false;
        _retry.IsVisible = false;
        _groups.IsEnabled = true;
        _groups.Text = string.Join(Environment.NewLine, groups);
        RenderPreview();
    }

    public void SetError(string error)
    {
        _loading = false;
        _groups.IsEnabled = false;
        _confirm.IsEnabled = false;
        _preview.Text = string.Empty;
        _retry.IsVisible = true;
        _error.Text = error;
    }

    private void RenderPreview()
    {
        if (_loading) return;
        var parsed = SentencePhrasing.ParseGroups(_groups.Text);
        _preview.Text = parsed.Validation.IsValid
            ? SentencePhrasing.GetDisplayText(parsed.Text, parsed.BreakAfterWordIndices)
            : string.Empty;
        _error.Text = parsed.Validation.IsValid ? string.Empty : parsed.Validation.Error;
        _confirm.IsEnabled = parsed.Validation.IsValid;
    }
}
