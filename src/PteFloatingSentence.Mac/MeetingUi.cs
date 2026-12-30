using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using PteFloatingSentence.Core;
using PteFloatingSentence.Mac.Infrastructure;
using PteFloatingSentence.Windows.Infrastructure;
using PteFloatingSentence.Windows.LiveTranscript;
using static PteFloatingSentence.Mac.SettingsUi;

namespace PteFloatingSentence.Mac;

/// <summary>Workspace with a history panel beside it, or below it when the window is narrow.</summary>
internal sealed class MeetingLayout : ScrollViewer
{
    private const double SideBySideWidth = 850;
    private const double MinWorkspace = 354;
    private readonly Control _workspace, _history, _jump, _list;
    private readonly double _besideList;

    /// <param name="jump">Button that scrolls to the history; hidden while the history is already beside the page.</param>
    /// <param name="list">The history list. It grows with the window.</param>
    /// <param name="besideList">Height the rest of the history panel needs.</param>
    public MeetingLayout(Control workspace, Control history, Control jump, Control list, double besideList)
    {
        (_workspace, _history, _jump, _list, _besideList) = (workspace, history, jump, list, besideList);
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        Content = new Grid { Children = { workspace, history } };
        SizeChanged += (_, _) => Arrange();
        Arrange();
    }

    public void ShowHistory() => _history.BringIntoView();
    public void ShowWorkspace() => Offset = default;

    private void Arrange()
    {
        var stacked = Bounds.Width < SideBySideWidth;
        var grid = (Grid)Content!;
        grid.ColumnDefinitions = new(stacked ? "*" : "*,284");
        grid.RowDefinitions = new(stacked ? "Auto,Auto" : "Auto");
        Grid.SetColumn(_history, stacked ? 0 : 1);
        Grid.SetRow(_history, stacked ? 1 : 0);
        _history.Margin = stacked ? new(0, 14, 0, 0) : new(16, 0, 0, 0);
        _workspace.Height = Math.Max(MinWorkspace, Bounds.Height);
        _history.Height = stacked ? double.NaN : _workspace.Height;
        _jump.IsVisible = stacked;
        _list.Height = stacked ? double.NaN : Math.Max(120, _workspace.Height - _besideList);
        _list.MaxHeight = stacked ? 320 : double.PositiveInfinity;
    }
}

internal static class MeetingUi
{
    internal const string DefaultMicrophone = "macOS default";

    internal static T Named<T>(T control, string name) where T : Control
    {
        AutomationProperties.SetName(control, name);
        return control;
    }

    internal static T Tip<T>(T control, string text) where T : Control
    {
        ToolTip.SetTip(control, text);
        return control;
    }

    internal static TextBlock Muted(string text) => Copy(text, 12, Subtle);

    internal static void Enable(bool enabled, params Control[] controls)
    {
        foreach (var control in controls) control.IsEnabled = enabled;
    }

    /// <summary>Two-line rows for saved items: name, then details.</summary>
    internal static ListBox History<T>(string name, Func<T, (string Title, string Detail)> describe) where T : class
    {
        var list = new ListBox { MinHeight = 120, MaxHeight = 320 };
        list.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<T>((item, _) =>
        {
            if (item is null) return new Panel();
            var (title, detail) = describe(item);
            return new StackPanel { Spacing = 2, Children = { Copy(title, 13, Primary, true), Muted(detail) } };
        });
        return Named(list, name);
    }

    /// <summary>Fills a microphone picker. The choice is shared by Live Transcript, Conversation and Retell Lecture.</summary>
    internal static void LoadMicrophones(ComboBox box, IReadOnlyList<AudioDeviceInfo> inputs, string? selected)
    {
        var items = new List<AudioDeviceInfo> { new("", DefaultMicrophone) };
        items.AddRange(inputs);
        box.DisplayMemberBinding = new Avalonia.Data.Binding(nameof(AudioDeviceInfo.Name));
        box.ItemsSource = items;
        box.SelectedItem = items.FirstOrDefault(i => i.Id == (selected ?? "")) ?? items[0];
    }

    internal static string? SelectedMicrophone(ComboBox box) =>
        box.SelectedItem is AudioDeviceInfo { Id.Length: > 0 } device ? device.Id : null;

    internal static Task CopyAsync(Control owner, string text) =>
        TopLevel.GetTopLevel(owner)?.Clipboard?.SetTextAsync(text) ?? Task.CompletedTask;

    /// <summary>Asks where to save a .txt file. Returns the message to show, or null when cancelled.</summary>
    internal static async Task<string?> ExportAsync(Control owner, string name, string text)
    {
        try
        {
            if (TopLevel.GetTopLevel(owner)?.StorageProvider is not { } storage) return null;
            var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                SuggestedFileName = TranscriptRecordingRules.ToFileName(name), DefaultExtension = "txt",
                FileTypeChoices = [new FilePickerFileType("Text file") { Patterns = ["*.txt"] }]
            });
            if (file == null) return null;
            await using var stream = await file.OpenWriteAsync();
            await using var writer = new StreamWriter(stream);
            await writer.WriteAsync(text);
            return $"Exported to {file.Name}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return $"Could not export: {ex.Message}"; }
    }
}

/// <summary>Services shared by Live Transcript and Conversation. Tests replace them, so no test opens a device.</summary>
public sealed class MeetingServices
{
    public required TranscriptRecordingStore Recordings { get; init; }
    public required ConversationStore Conversations { get; init; }
    public required MacKeychainApiKeyStore DeepgramKey { get; init; }
    public AiTranscriptAssistant? Assistant { get; init; }
    public Func<IAudioCapture> NewCapture { get; init; } = () => new MacAudioCapture();
    public Func<IReadOnlyList<AudioDeviceInfo>> Microphones { get; init; } = MacAudioDevices.Inputs;
    public Func<CancellationToken, Task<bool>> MicrophoneAccess { get; init; } = MacMicrophoneAccess.EnsureAsync;
    /// <summary>Null uses Deepgram when a key exists and Whisper otherwise.</summary>
    public Func<string?, ITranscriptionEngine>? NewEngine { get; init; }
    public Func<ISentenceAudioPlayback>? NewPlayback { get; init; }
    public Func<string, CancellationToken, Task> LocalVoice { get; init; } = MacSpeech.ReadAsync;
    public Func<(string Voice, double Speed)> Voice { get; init; } =
        () => (EdgeNeuralTtsService.DefaultVoice, 1.0);

    /// <summary>The Keychain can refuse access; offline recognition still works then.</summary>
    internal string? LoadDeepgramKey()
    {
        try { return DeepgramKey.Load(); }
        catch (InvalidOperationException) { return null; }
    }

    internal LiveTranscriptSession NewSession(IAudioCapture capture, LiveTranscriptOptions options, TranscriptRecordingStore? store) =>
        new(capture, options, LoadDeepgramKey(), store, NewEngine);

    /// <summary>Null when the microphone can be used, otherwise what to tell the user.</summary>
    internal async Task<string?> MicrophoneProblemAsync()
    {
        try { return await MicrophoneAccess(CancellationToken.None) ? null : RetellView.NoAccess; }
        catch (InvalidOperationException ex) { return ex.Message; }
    }
}
