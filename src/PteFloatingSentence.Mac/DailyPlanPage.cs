using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using PteFloatingSentence.Windows;
using PteFloatingSentence.Core;
using PteFloatingSentence.Mac.Infrastructure;
using PteFloatingSentence.Windows.Infrastructure;
using static PteFloatingSentence.Mac.SettingsUi;

namespace PteFloatingSentence.Mac;

internal sealed class DailyPlanPage : UserControl
{
    private readonly DailyPlanPresenter _presenter;

    public DailyPlanPage(DailySessionController run, ISentenceAudioPlayback? audio, IWritingCoach? coach, ShadowingVoice? voice = null)
    {
        _presenter = new DailyPlanPresenter(run, audio, screen => Render(screen, run, coach));
        var store = new MacKeychainApiKeyStore(account: "shadowing-speech");
        _presenter.AttachVoice(voice ?? new ShadowingVoice(() => new MacRetellRecorder(), () => new MacAudioPlayer(),
            MacMicrophoneAccess.EnsureAsync, new SpeechProfileStore(store.Load, store.Save, store.Clear),
            new AzurePronunciation().AssessAsync, callback => Avalonia.Threading.Dispatcher.UIThread.Post(callback))
        {
            History = new(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(new MacSettingsStore().FilePath)!, "shadowing-history.json"))
        });
    }

    private Control VoiceCard(VoicePanel panel)
    {
        var body = Column(Copy("Your recording", 15, Success, true), Copy(panel.Text, 14));
        TextBox? resource = null, key = null;
        if (panel.Resource != null)
        {
            resource = new TextBox { Text = panel.Resource, PlaceholderText = "Resource name", MaxLength = 63 };
            key = new TextBox { PasswordChar = '•', PlaceholderText = "Speech key" };
            body.Children.Add(Column(Hint("Resource name"), resource, Hint("Speech key"), key));
        }
        body.Children.Add(Flow(panel.Commands.Select(label => Command(label, async () =>
        {
            var password = label == "Save" ? key?.Text ?? "" : "";
            if (key != null) key.Text = "";
            await _presenter.VoiceCommandAsync(label, resource?.Text ?? "", password);
        }, label is "Record" or "Stop" or "Save" or "Play mine" or "Send to Azure" ? "" : "secondary")).ToArray()));
        return PanelCard(body);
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
        if (screen.Voice is { } panel) body.Children.Add(VoiceCard(panel));
        Content = new ScrollViewer { Content = PanelCard(body, true) };
        input?.Focus();
    }
}
