using System.Windows;
using System.Windows.Input;
using PteFloatingSentence.Windows.Infrastructure;
using PteFloatingSentence.Core;
using Button = System.Windows.Controls.Button;

namespace PteFloatingSentence.Windows;

public partial class DailyPlanPage : System.Windows.Controls.UserControl, IDisposable
{
    private readonly ISentenceAudioPlayback _audio;
    private readonly DailyPlanPresenter _presenter;
    internal Func<bool> MicBusy { get; set; } = () => false;

    public DailyPlanPage(DailySessionController run, IWritingCoach? coach) : this(run, coach, null) { }

    internal DailyPlanPage(DailySessionController run, IWritingCoach? coach, ShadowingVoice? voice)
    {
        InitializeComponent();
        _audio = new SentenceAudioPlayback(new NAudioPlayer(), new EdgeNeuralTtsService(), new AudioCacheManager());
        _presenter = new DailyPlanPresenter(run, _audio, screen => Render(screen, run, coach));
        var store = new ProtectedApiKeyStore(fileName: "shadowing-speech.dpapi");
        _presenter.AttachVoice(voice ?? new ShadowingVoice(() => new RetellRecorder(), NAudioPlayer.ForShadowing,
            _ => Task.FromResult(true),
            new SpeechProfileStore(store.Load, store.Save, () => System.IO.File.Delete(store.FilePath)),
            new AzurePronunciation().AssessAsync, callback => Dispatcher.InvokeAsync(callback))
        {
            MicBusy = () => MicBusy(),
            History = new(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(new JsonSettingsStore().FilePath)!, "shadowing-history.json"))
        });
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
        RenderVoice(null);
    }

    private void Render(DailyScreen screen, DailySessionController run, IWritingCoach? coach)
    {
        RenderVoice(screen.Voice);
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

    private void RenderVoice(VoicePanel? panel)
    {
        VoiceCard.Visibility = panel == null ? Visibility.Collapsed : Visibility.Visible;
        VoiceActions.Children.Clear();
        SpeechKey.Clear();
        SpeechResource.Text = panel?.Resource ?? "";
        SpeechSetup.Visibility = panel?.Resource == null ? Visibility.Collapsed : Visibility.Visible;
        VoiceStatus.Text = panel?.Text ?? "";
        if (panel == null) return;
        foreach (string label in panel.Commands)
        {
            var button = new Button { Content = label, Padding = new Thickness(12, 7, 12, 7), Margin = new Thickness(0, 4, 8, 4) };
            button.SetResourceReference(StyleProperty, label is "Record" or "Stop" or "Save" or "Play mine" or "Send to Azure"
                ? "PrimaryButtonStyle" : "SecondaryButtonStyle");
            button.Click += async (_, _) => await _presenter.VoiceCommandAsync(label, SpeechResource.Text,
                label == "Save" ? SpeechKey.Password : "");
            VoiceActions.Children.Add(button);
        }
    }

    public void Dispose()
    {
        Leave();
        _audio.Dispose();
    }
}
