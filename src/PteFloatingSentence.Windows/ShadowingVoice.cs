using System.IO;
using System.Text.Json;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;
#if !WINDOWS
using IRetellRecorder = PteFloatingSentence.Mac.Infrastructure.IRetellRecorder;
#endif

namespace PteFloatingSentence.Windows;

internal sealed record VoicePanel(string Text, string[] Commands, bool Modal = false, string? Resource = null);

/// <summary>The whole profile goes in one protected store entry. Never copy either field to AppSettings.</summary>
internal sealed class SpeechProfileStore(Func<string?> read, Action<string> write, Action clear)
{
    public sealed class Profile
    {
        public required string Resource { get; init; }
        public required string Key { get; init; }
    }

    public Profile? Load()
    {
        if (read() is not { Length: > 0 } json) return null;
        var p = JsonSerializer.Deserialize<Profile>(json);
        return p != null && !string.IsNullOrWhiteSpace(p.Key) && !string.IsNullOrWhiteSpace(p.Resource)
            && AzurePronunciation.IsValidResource(p.Resource) ? p : null;
    }

    public void Save(string resource, string key) =>
        write(JsonSerializer.Serialize(new Profile { Resource = resource, Key = key }));
    public void Clear() => clear();
}

/// <summary>One in-memory take per shadowing target. All state transitions run on the UI thread.</summary>
internal sealed class ShadowingVoice(
    Func<IRetellRecorder> recorder, Func<IAudioPlayer> player, Func<CancellationToken, Task<bool>> access,
    SpeechProfileStore profiles,
    Func<string, string, string, byte[], CancellationToken, Task<PronunciationReport>> assess,
    Action<Action> post, Func<CancellationToken, Task>? timeout = null)
{
    private enum Phase { Ready, Permission, Recording, Playing, Setup, Confirm, Sending }
    private Phase _phase;
    public Func<bool> MicBusy { get; set; } = () => false;
    public ShadowingHistory History { get; init; } = new();
    private Guid _takeId;
    private bool _sendAttempted;
    private byte[]? _pcm;
    private string _target = "";
    private string _notice = "";
    private string _resource = "";
    private PronunciationReport? _report;
    private IRetellRecorder? _recorder;
    private IAudioPlayer? _player;
    private string? _file;
    private CancellationTokenSource? _request;
    public event Action? Changed;

    public VoicePanel Panel(bool showWords)
    {
        switch (_phase)
        {
            case Phase.Permission: return new("Waiting for microphone permission…", ["Cancel"], true);
            case Phase.Recording: return new("● Recording · microphone only · stops after 20 seconds", ["Stop", "Cancel"], true);
            case Phase.Playing: return new("Playing your recording…", ["Stop playback"], true);
            case Phase.Setup:
                return new(("Azure Speech · en-US\nUse the resource name from https://<name>.cognitiveservices.azure.com/ " +
                    "and its Speech key. Save stores both in Windows DPAPI or macOS Keychain. Clear removes them.\n" + _notice).TrimEnd(),
                    ["Save", "Clear", "Cancel"], true, _resource);
            case Phase.Confirm:
                return new($"Send this recording and its English reference text to Microsoft Azure Speech ({_resource}) for scoring? " +
                    "Your Azure account may be charged. Only this take will be sent. Scores, reference text and weak words are saved locally for the last 100 takes.", ["Send to Azure", "Cancel"], true);
            case Phase.Sending: return new("Assessing pronunciation with Azure Speech… Cancel stops waiting. Audio already sent cannot be recalled.", ["Cancel"], true);
        }
        var privacy = _report != null ? "Sent to Azure for scoring."
            : _sendAttempted ? "Azure may have received this take." : "Local until you choose Send to Azure.";
        var text = _pcm == null ? "Record up to 20 seconds. Listening back is local."
            : $"Your take · {_pcm.Length / 32000.0:0.0} s · {privacy}";
        text += " Changing target or leaving discards the recording. Delete take keeps score history.";
        if (_notice.Length > 0) text += "\n" + _notice;
        if (_report != null) text += "\n\n" + _report.Format(showWords);
        return new(text, _pcm == null ? ["Record", "Azure setup"] :
            ["Play mine", "Record again", "Score pronunciation", "Delete take", "Azure setup"]);
    }

    public async Task HandleAsync(string command, string reference, string resource = "", string key = "")
    {
        // Ignore stale clicks, in particular a send after Cancel or after a target change.
        if (!Panel(false).Commands.Contains(command)) return;
        _notice = "";
        if (command is ("Record" or "Record again" or "Play mine") && MicBusy())
        {
            _notice = "End the active Meeting or Conversation first.";
            Changed?.Invoke();
            return;
        }
        switch (command)
        {
            case "Record": case "Record again": await RecordAsync(reference); return;
            case "Stop": FinishRecording(); return;
            case "Play mine": await PlayAsync(); return;
            case "Delete take": Reset(); break;
            case "Stop playback": case "Cancel": EndOperation(); break;
            case "Azure setup": case "Score pronunciation": case "Clear": case "Save": case "Send to Azure":
                await ConfigureOrSendAsync(command, reference, resource.Trim(), key.Trim());
                return;
        }
        Changed?.Invoke();
    }

    private async Task ConfigureOrSendAsync(string command, string reference, string resource, string key)
    {
        try
        {
            if (command == "Clear")
            {
                profiles.Clear();
                _resource = "";
                _phase = Phase.Ready;
                _notice = "Azure credentials cleared.";
            }
            else if (command == "Save")
            {
                _resource = resource;
                if (!AzurePronunciation.IsValidResource(resource) || string.IsNullOrWhiteSpace(key) || key.Any(char.IsWhiteSpace))
                    _notice = "Enter a resource name without the URL and a Speech key.";
                else
                {
                    profiles.Save(resource, key);
                    _phase = Phase.Ready;
                    _notice = "Saved locally. Choose Score pronunciation after recording.";
                }
            }
            else
            {
                var profile = profiles.Load();
                if (command == "Azure setup" || profile == null)
                {
                    _phase = Phase.Setup;
                    _resource = profile?.Resource ?? "";
                    _notice = profile == null ? "Set up a Speech resource to enable scoring." : "A key is saved. Enter both fields to replace it.";
                }
                else if (command == "Score pronunciation")
                {
                    _resource = profile.Resource;
                    _phase = Phase.Confirm;
                }
                else if (_pcm != null && reference == _target && _resource == profile.Resource)
                {
                    await SendAsync(profile);
                    return;
                }
                else { _phase = Phase.Ready; _notice = "Settings or phrase changed. Confirm again."; }
            }
        }
        catch (Exception)
        {
            _phase = Phase.Setup;
            _notice = "Could not access the protected credentials. Check system permissions or replace the saved key.";
        }
        Changed?.Invoke();
    }

    private async Task SendAsync(SpeechProfileStore.Profile profile)
    {
        _sendAttempted = true;
        _phase = Phase.Sending;
        _report = null;
        var request = _request = new();
        Changed?.Invoke();
        try
        {
            var score = await assess(profile.Resource, profile.Key, _target, _pcm!, request.Token);
            if (_request != request) return;
            _report = score;
            try { History.Save(_takeId, _target, score, DateTimeOffset.UtcNow); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
            {
                _notice = "Could not save this score. Check local storage or open Score history.";
            }
        }
        catch (Exception ex)
        {
            if (_request == request)
                _notice = ex is PronunciationException ? ex.Message : "Scoring unavailable. Check your connection and try again.";
        }
        if (_request == request)
        {
            EndOperation();
            Changed?.Invoke();
        }
    }

    private async Task RecordAsync(string reference)
    {
        _phase = Phase.Permission;
        var request = _request = new();
        Changed?.Invoke();
        try
        {
            var allowed = await access(request.Token);
            if (_request != request) return;
            if (!allowed)
            {
                FinishOperation("Microphone access is off. Allow EnglishFloating in system privacy settings.");
                return;
            }
            var mic = _recorder = recorder();
            mic.Interrupted += () => post(() =>
            {
                if (_recorder == mic) FinishOperation("Microphone disconnected. Reconnect and try again.");
            });
            mic.Start();
            if (_request != request) return;
            _phase = Phase.Recording;
            _recordingTarget = reference;
            Changed?.Invoke();
            _ = AutoStopAsync(request);
        }
        catch (Exception)
        {
            if (_request == request) FinishOperation("Microphone unavailable. Check the input device and microphone permissions.");
        }
    }

    private string _recordingTarget = "";

    private async Task AutoStopAsync(CancellationTokenSource request)
    {
        try
        {
            await (timeout?.Invoke(request.Token) ?? Task.Delay(TimeSpan.FromSeconds(20), request.Token));
            if (_request == request) FinishRecording();
        }
        catch (OperationCanceledException) { }
    }

    private void FinishRecording()
    {
        byte[] pcm;
        try { pcm = _recorder!.Stop(); }
        catch (Exception) { FinishOperation("Recording interrupted. Please try again."); return; }
        if (pcm.Length < 6400 || pcm.Length % 2 != 0 || !HasSignal(pcm))
        {
            FinishOperation("Recording too short or silent. Check your microphone and try again.");
            return;
        }
        _pcm = pcm.Length > 640000 ? pcm[..640000] : pcm;
        _sendAttempted = false;
        _takeId = Guid.NewGuid();
        _target = _recordingTarget;
        _report = null;
        EndOperation();
        Changed?.Invoke();
    }

    private static bool HasSignal(byte[] pcm)
    {
        for (int i = 0; i < pcm.Length; i += 2)
            if (BitConverter.ToInt16(pcm, i) is < -64 or > 64) return true;
        return false;
    }

    private async Task PlayAsync()
    {
        _phase = Phase.Playing;
        var request = _request = new();
        try
        {
            _file = Path.Combine(Path.GetTempPath(), $"englishfloating-{Guid.NewGuid():N}.wav");
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            using (var stream = new FileStream(_file, options)) stream.Write(AzurePronunciation.ToWave(_pcm!));
            _player = player();
            Changed?.Invoke();
            void Complete(string message) => post(() =>
            {
                if (_request == request) FinishOperation(message);
            });
            await _player.PlayFileAsync(_file, () => Complete(""), _ => Complete("Playback failed. Check the audio output."));
        }
        catch (Exception)
        {
            if (_request == request) FinishOperation("Could not play the recording. Check storage and audio output.");
        }
    }

    private void FinishOperation(string message)
    {
        EndOperation();
        _notice = message;
        Changed?.Invoke();
    }

    private void EndOperation()
    {
        _phase = Phase.Ready;
        var request = _request;
        _request = null;
        request?.Cancel();
        request?.Dispose();
        var mic = _recorder;
        _recorder = null;
        mic?.Dispose();
        _player?.Dispose();
        _player = null;
        if (_file != null) _ = RemoveFileAsync(_file);
        _file = null;
    }

    private static async Task RemoveFileAsync(string file)
    {
        // A Windows audio device may still have the WAV open while shutting down.
        for (int attempt = 0; attempt < 5; attempt++)
        {
            try { File.Delete(file); return; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                await Task.Delay(100 * (attempt + 1)).ConfigureAwait(false);
            }
        }
    }

    public void Reset()
    {
        EndOperation();
        _sendAttempted = false;
        _pcm = null;
        _report = null;
        _notice = _target = _recordingTarget = _resource = "";
    }
}
