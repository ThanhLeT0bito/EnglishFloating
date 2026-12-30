using System.Windows;
using System.Windows.Input;
using PteFloatingSentence.Windows.Infrastructure;
using Button = System.Windows.Controls.Button;

namespace PteFloatingSentence.Windows;

public partial class DailyPlanPage : System.Windows.Controls.UserControl, IDisposable
{
    private readonly ISentenceAudioPlayback _audio;
    private readonly DailyPlanPresenter _presenter;

    public DailyPlanPage(DailySessionController run, IWritingCoach? coach)
    {
        InitializeComponent();
        _audio = new SentenceAudioPlayback(new NAudioPlayer(), new EdgeNeuralTtsService(), new AudioCacheManager());
        _presenter = new DailyPlanPresenter(run, _audio, screen => Render(screen, run, coach));
        Answer.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            _presenter.Choose(_presenter.InputCommand, Answer.Text);
        };
    }

    public void Open() => _presenter.Open();
    public void Leave()
    {
        _presenter.Leave();
        Trainer.Content = null;
        Answer.Clear();
        Prompt.Text = "";
    }

    private void Render(DailyScreen screen, DailySessionController run, IWritingCoach? coach)
    {
        Heading.Text = screen.Title;
        Prompt.Text = screen.Body;
        Trainer.Content = screen.Group is { } group
            ? new MistakeTrainerView(run.History, group, run.Session!.Current!.AttemptId,
                _presenter.Completed, coach, run.Settings, run.AllowExample(group), run.MarkAnswerSeen) : null;
        Answer.Visibility = screen.Input is null ? Visibility.Collapsed : Visibility.Visible;
        Answer.Text = screen.Input ?? "";
        Actions.Children.Clear();
        foreach (var label in screen.Commands)
        {
            var button = new Button { Content = label, Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 4, 8, 4) };
            button.SetResourceReference(StyleProperty, label is "Start" or "Resume" or "Check" or "Compare" or "Next" or "Show answer"
                ? "PrimaryButtonStyle" : "SecondaryButtonStyle");
            button.Click += (_, _) => _presenter.Choose(label, Answer.Text);
            Actions.Children.Add(button);
        }
        if (screen.Input != null) { Answer.Focus(); Answer.CaretIndex = Answer.Text.Length; }
    }

    public void Dispose()
    {
        Leave();
        _audio.Dispose();
    }
}
