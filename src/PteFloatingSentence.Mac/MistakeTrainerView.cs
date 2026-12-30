using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows;
using PteFloatingSentence.Windows.Infrastructure;
using static PteFloatingSentence.Mac.SettingsUi;

namespace PteFloatingSentence.Mac;

public sealed class MistakeTrainerView : UserControl
{
    private readonly MistakeTrainerSession _session;
    private readonly TextBlock _prompt = Heading("");
    private readonly TextBlock _feedback = Copy("", 14, Sky);
    private readonly TextBox _answer = new() { PlaceholderText = "Your answer", TextWrapping = TextWrapping.Wrap, MaxHeight = 150 };
    private readonly Button _primary;
    private readonly Button _reveal;
    private readonly Button _generate;
    private readonly Button _skip;

    public MistakeTrainerView(WritingHistoryBook history, WritingMistakeGroup group, Guid attemptId,
        Action<TrainerReview> saved, IWritingCoach? coach = null, AppSettings? settings = null, bool allowExample = true, Action? answerSeen = null)
        : this(new MistakeTrainerSession(history, coach, settings, group, attemptId, saved, allowExample, answerSeen), null) { }

    internal MistakeTrainerView(WritingHistoryBook history, IWritingCoach? coach, AppSettings? settings, Action close)
        : this(new MistakeTrainerSession(history, coach, settings), close) { }

    private MistakeTrainerView(MistakeTrainerSession session, Action? close)
    {
        _session = session;
        _primary = Command("", () => Advance(), "");
        _reveal = Command("Show correction", () => Advance(true));
        _generate = Command("", Generate);
        _skip = Command("Skip", () => { session.Skip(); Refresh(true); });
        var actions = Flow(_primary, _reveal, _generate, _skip);
        if (close != null) actions.Children.Add(Command("Back to Writing", () => { session.Cancel(); close(); }));
        HideWhenEmpty(_feedback);
        Content = PanelCard(Column(_prompt, _answer, _feedback, actions), true);
        _answer.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            if (!_answer.IsReadOnly) Advance();
        };
        AttachedToVisualTree += (_, e) =>
        {
            if (e.RootVisual is Window window) window.PropertyChanged += WindowChanged;
        };
        DetachedFromVisualTree += (_, e) =>
        {
            if (e.RootVisual is Window window) window.PropertyChanged -= WindowChanged;
            session.Cancel();
            Refresh();
        };
        Refresh();
    }

    private void WindowChanged(object? sender, Avalonia.AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == IsVisibleProperty && sender is Window { IsVisible: false })
        {
            _session.Cancel();
            Refresh();
        }
    }

    private async void Generate()
    {
        if (_session.Busy) { _session.Cancel(); Refresh(); return; }
        var task = _session.GenerateAsync();
        Refresh();
        Refresh(await task);
    }

    private void Advance(bool reveal = false)
    {
        _session.Advance(_answer.Text ?? "", reveal);
        Refresh(_session.Current is { Reviewing: false } && _session.Feedback.Length == 0);
    }

    private void Refresh(bool reset = false)
    {
        var current = _session.Current;
        _prompt.Text = _session.Prompt;
        _feedback.Text = _session.Feedback;
        _primary.Content = _session.ActionLabel;
        _answer.IsVisible = _primary.IsVisible = current != null;
        _answer.IsReadOnly = _session.Busy || current?.Reviewing == true;
        _primary.IsEnabled = _reveal.IsEnabled = !_session.Busy;
        _skip.IsVisible = _session.Standalone && current != null;
        _reveal.IsVisible = current?.Reviewing == false;
        _generate.IsVisible = _session.CanGenerate;
        _generate.Content = _session.Busy ? "Cancel" : _session.GenerateLabel;
        if (reset) { _answer.Text = ""; _answer.Focus(); }
    }
}
