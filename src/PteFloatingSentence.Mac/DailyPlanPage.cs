using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using PteFloatingSentence.Windows;
using PteFloatingSentence.Windows.Infrastructure;
using static PteFloatingSentence.Mac.SettingsUi;

namespace PteFloatingSentence.Mac;

internal sealed class DailyPlanPage : UserControl
{
    private readonly DailyPlanPresenter _presenter;

    public DailyPlanPage(DailySessionController run, ISentenceAudioPlayback? audio, IWritingCoach? coach)
    {
        _presenter = new DailyPlanPresenter(run, audio, screen => Render(screen, run, coach));
    }

    public void Open() => _presenter.Open();
    public void Leave()
    {
        _presenter.Leave();
        Content = null;
    }

    private void Render(DailyScreen screen, DailySessionController run, IWritingCoach? coach)
    {
        var body = Column(Copy(screen.Title, 19, Sky, true));
        if (screen.Body.Length > 0) body.Children.Add(Copy(screen.Body, 16));
        if (screen.Group is { } group)
            body.Children.Add(new MistakeTrainerView(run.History, group, run.Session!.Current!.AttemptId,
                _presenter.Completed, coach, run.Settings, run.AllowExample(group), run.MarkAnswerSeen));

        TextBox? input = null;
        if (screen.Input != null)
        {
            input = new TextBox { Text = screen.Input, MaxHeight = 160, PlaceholderText = "Your answer", TextWrapping = TextWrapping.Wrap };
            input.KeyDown += (_, e) =>
            {
                if (e.Key != Key.Enter) return;
                e.Handled = true;
                _presenter.Choose(_presenter.InputCommand, input.Text ?? "");
            };
            body.Children.Add(input);
        }
        body.Children.Add(Flow(screen.Commands.Select(label =>
            Command(label, () => _presenter.Choose(label, input?.Text ?? ""),
                label is "Start" or "Resume" or "Check" or "Compare" or "Next" or "Show answer" ? "" : "secondary")).ToArray()));
        Content = new ScrollViewer { Content = PanelCard(body, true) };
        input?.Focus();
    }
}
