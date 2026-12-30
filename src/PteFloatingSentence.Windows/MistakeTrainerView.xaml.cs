using System.Windows;
using System.Windows.Input;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace PteFloatingSentence.Windows;

public partial class MistakeTrainerView : System.Windows.Controls.UserControl
{
    private readonly MistakeTrainerSession _session;
    private readonly Action? _close;

    public MistakeTrainerView(WritingHistoryBook history, WritingMistakeGroup group, Guid attemptId,
        Action<TrainerReview> saved, IWritingCoach? coach = null, AppSettings? settings = null, bool allowExample = true, Action? answerSeen = null)
        : this(new MistakeTrainerSession(history, coach, settings, group, attemptId, saved, allowExample, answerSeen), null) { }

    internal MistakeTrainerView(WritingHistoryBook history, IWritingCoach? coach, AppSettings? settings, Action close)
        : this(new MistakeTrainerSession(history, coach, settings), close) { }

    private MistakeTrainerView(MistakeTrainerSession session, Action? close)
    {
        InitializeComponent();
        _session = session;
        _close = close;
        IsVisibleChanged += (_, _) =>
        {
            if (!IsVisible) { session.Cancel(); Refresh(); }
        };
        Unloaded += (_, _) => session.Cancel();
        Refresh();
    }

    private void Answer_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        if (!e.IsRepeat && !Answer.IsReadOnly) Advance();
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        _session.Cancel();
        _close?.Invoke();
    }
    private void Skip_Click(object sender, RoutedEventArgs e) { _session.Skip(); Refresh(true); }
    private void Primary_Click(object sender, RoutedEventArgs e) => Advance();
    private void Reveal_Click(object sender, RoutedEventArgs e) => Advance(true);

    private async void Generate_Click(object sender, RoutedEventArgs e)
    {
        if (_session.Busy) { _session.Cancel(); Refresh(); return; }
        var task = _session.GenerateAsync();
        Refresh();
        Refresh(await task);
    }

    private void Advance(bool reveal = false)
    {
        _session.Advance(Answer.Text, reveal);
        Refresh(_session.Current is { Reviewing: false } && _session.Feedback.Length == 0);
    }

    private void Refresh(bool reset = false)
    {
        var current = _session.Current;
        PromptText.Text = _session.Prompt;
        Feedback.Text = _session.Feedback;
        Feedback.Visibility = Feedback.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        Primary.Content = _session.ActionLabel;
        Answer.Visibility = Primary.Visibility = current != null ? Visibility.Visible : Visibility.Collapsed;
        Answer.IsReadOnly = _session.Busy || current?.Reviewing == true;
        Primary.IsEnabled = Reveal.IsEnabled = !_session.Busy;
        CloseButton.Visibility = _session.Standalone ? Visibility.Visible : Visibility.Collapsed;
        Skip.Visibility = _session.Standalone && current != null ? Visibility.Visible : Visibility.Collapsed;
        Reveal.Visibility = current?.Reviewing == false ? Visibility.Visible : Visibility.Collapsed;
        Generate.Visibility = _session.CanGenerate ? Visibility.Visible : Visibility.Collapsed;
        Generate.Content = _session.Busy ? "Cancel" : _session.GenerateLabel;
        if (reset) { Answer.Clear(); Answer.Focus(); }
    }
}
