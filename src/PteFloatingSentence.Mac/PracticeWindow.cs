using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows;

namespace PteFloatingSentence.Mac;

public sealed class PracticeWindow : Window
{
    private readonly MacAppController _controller;
    private readonly Action<bool> _activeChanged;
    private bool _active;
    private readonly TextBlock _title = new() { Foreground = Brushes.LightGray };
    private readonly TextBlock _masked = new() { TextWrapping = TextWrapping.Wrap, FontSize = 25, Foreground = Brushes.White };
    private readonly TextBlock _feedback = new() { Foreground = Brushes.LightGray };
    private readonly TextBox _answer = new() { PlaceholderText = "Type the missing word, then press Enter" };
    private ReviewPracticeSession? _session;

    public PracticeWindow(MacAppController controller, Action openSettings, Action<bool> activeChanged)
    {
        _controller = controller;
        _activeChanged = activeChanged;
        Title = "EnglishFloating practice";
        Topmost = true;
        ShowInTaskbar = false;
        Width = 760;
        Height = 180;
        WindowDecorations = Avalonia.Controls.WindowDecorations.None;
        MacWindowSpaces.Attach(this);
        Background = new SolidColorBrush(Color.Parse("#14243A"));
        var body = new StackPanel { Margin = new Thickness(14), Spacing = 8 };
        var header = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        var back = new Button { Content = "‹" };
        var next = new Button { Content = "›" };
        var settings = new Button { Content = "⚙" };
        var exit = new Button { Content = "Stop practice" };
        back.Click += (_, _) => { _session?.MovePreviousSentence(); Refresh(); };
        next.Click += (_, _) => { _session?.MoveNextSentence(); Refresh(); };
        settings.Click += (_, _) => openSettings();
        exit.Click += (_, _) => Stop();
        _title.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) BeginMoveDrag(e);
        };
        header.Children.Add(back);
        header.Children.Add(next);
        header.Children.Add(_title);
        header.Children.Add(settings);
        header.Children.Add(exit);
        body.Children.Add(header);
        body.Children.Add(_masked);
        body.Children.Add(_answer);
        body.Children.Add(_feedback);
        _answer.KeyDown += (_, e) =>
        {
            if (e.Key is Key.Enter or Key.Space)
            {
                e.Handled = true;
                Submit();
            }
        };
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                Stop();
            }
        };
        Content = body;
    }

    public void Start(StudyList list)
    {
        _session = new ReviewPracticeSession(list, onSentenceCompleted: (sentenceId, completed) =>
            _controller.Update(StudyListRules.MarkSentenceCompleted(_controller.Settings, list.Id, sentenceId, completed)));
        Refresh();
        _active = true;
        _activeChanged(true);
        Show();
        Activate();
        _answer.Focus();
    }

    public void Stop()
    {
        if (!_active) return;
        _active = false;
        Hide();
        _activeChanged(false);
    }

    private void Submit()
    {
        if (_session is null) return;
        var result = _session.Submit(_answer.Text ?? string.Empty);
        _feedback.Text = result.IsCorrect ? "Correct." : "Try again.";
        if (result.IsCorrect)
        {
            _answer.Text = string.Empty;
            if (result.IsComplete)
            {
                if (_session.IsAllSentencesCompleted)
                {
                    _feedback.Text = "List complete. You can restart from Settings.";
                    Refresh();
                }
                else
                {
                    _session.MoveNextSentence();
                    Refresh();
                }
            }
            else Refresh();
        }
    }

    private void Refresh()
    {
        if (_session is null) return;
        _title.Text = $"{_session.List.Name} · {_session.SentenceIndex + 1} / {_session.List.Sentences.Count}";
        _masked.Text = PracticeDisplayProjection.GetDisplayText(_session);
        _answer.IsEnabled = !_session.IsComplete;
    }
}
