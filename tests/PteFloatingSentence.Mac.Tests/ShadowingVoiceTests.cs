using PteFloatingSentence.Core;
using PteFloatingSentence.Mac.Infrastructure;
using PteFloatingSentence.Windows;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Mac.Tests;

[TestClass]
public sealed class ShadowingVoiceTests
{
    private const string Model = "Could you clarify";
    private sealed class Mic : IRetellRecorder
    {
        public event Action? Interrupted;
        public bool Started, Disposed;
        public byte[] Data = Enumerable.Repeat((byte)20, 16000).ToArray();
        public void Start() => Started = true;
        public byte[] Stop() => Data;
        public void Dispose() => Disposed = true;
        public void Disconnect() => Interrupted?.Invoke();
    }

    private sealed class Player : IAudioPlayer
    {
        public bool IsPlaying { get; private set; }
        public string? Path;
        public Action? Finish;
        public Task PlayFileAsync(string filePath, Action onEnded, Action<Exception> onError)
        {
            IsPlaying = true;
            Path = filePath;
            Finish = onEnded;
            return Task.CompletedTask;
        }
        public void Stop() => IsPlaying = false;
        public void Dispose() => Stop();
    }

    private readonly Mic _mic = new();
    private readonly Player _player = new();
    private int _sent;
    private string? _secret;
    private string? _reference;
    private readonly PronunciationReport _report = new(83, 80, 85, 100, [new("clarify", 62, "Mispronunciation")]);
    [TestMethod]
    public async Task HistoryWriteFailureKeepsLiveReport()
    {
        var file = Path.GetTempFileName();
        try
        {
            var voice = Make(history: new ShadowingHistory(Path.Combine(file, "blocked.json")));
            await voice.HandleAsync("Azure setup", Model);
            await voice.HandleAsync("Save", Model, "example-speech", "test-key");
            foreach (var command in new[] { "Record", "Stop", "Score pronunciation", "Send to Azure" })
                await voice.HandleAsync(command, Model);
            StringAssert.Contains(voice.Panel(true).Text, "83");
            StringAssert.Contains(voice.Panel(true).Text, "Could not save");
        }
        finally { File.Delete(file); }
    }

    private ShadowingVoice Make(Func<CancellationToken, Task<bool>>? permission = null,
        Func<CancellationToken, Task>? timeout = null, Task<PronunciationReport>? result = null, ShadowingHistory? history = null) =>
        new(() => _mic, () => _player, permission ?? (_ => Task.FromResult(true)),
            new SpeechProfileStore(() => _secret, value => _secret = value, () => _secret = null),
            (resource, key, text, pcm, token) =>
            {
                _sent++;
                _reference = text;
                return result ?? Task.FromResult(_report);
            }, callback => callback(), timeout) { History = history ?? new() };

    [TestMethod]
    public async Task LocalPlaybackCleansTemporaryWavAndNeverSendsAudio()
    {
        var voice = Make();
        Assert.IsFalse(_mic.Started);
        await voice.HandleAsync("Record", Model);
        Assert.IsTrue(_mic.Started);
        await voice.HandleAsync("Stop", Model);
        Assert.IsTrue(_mic.Disposed);
        await voice.HandleAsync("Play mine", Model);
        try
        {
            Assert.IsTrue(File.Exists(_player.Path));
            CollectionAssert.AreEqual(_mic.Data, File.ReadAllBytes(_player.Path!)[44..]);
            _player.Finish!();
            Assert.IsFalse(File.Exists(_player.Path));
            await voice.HandleAsync("Play mine", Model);
        }
        finally { voice.Reset(); }
        Assert.IsFalse(File.Exists(_player.Path));
        Assert.IsFalse(voice.Panel(true).Commands.Contains("Play mine"));
        Assert.AreEqual(0, _sent);
    }

    [TestMethod]
    public async Task RequireExplicitConfirmationAndHideWordDetails()
    {
        var voice = Make();
        Task Click(string command) => voice.HandleAsync(command, Model);
        await Click("Record");
        await Click("Stop");
        await Click("Score pronunciation");
        Assert.IsNotNull(voice.Panel(true).Resource);
        await voice.HandleAsync("Save", Model, "example-speech", "test-key");
        await Click("Score pronunciation");
        Assert.IsTrue(voice.Panel(true).Commands.Contains("Send to Azure"));
        await Click("Cancel");
        await Click("Send to Azure");
        Assert.AreEqual(0, _sent);
        await Click("Score pronunciation");
        await Click("Send to Azure");
        Assert.AreEqual(1, _sent);
        Assert.AreEqual(Model, _reference);
        StringAssert.Contains(voice.Panel(true).Text, "Sent to Azure");
        StringAssert.Contains(voice.Panel(true).Text, "83");
        StringAssert.Contains(voice.Panel(true).Text, "clarify");
        Assert.IsFalse(voice.Panel(false).Text.Contains("clarify"));
        await Click("Score pronunciation");
        await Click("Send to Azure");
        Assert.AreEqual(1, voice.History.Scores.Count);
        await Click("Delete take");
        Assert.AreEqual(1, voice.History.Scores.Count);
        Assert.IsFalse(voice.Panel(true).Text.Contains("83"));
        await Click("Azure setup");
        await Click("Clear");
        Assert.IsNull(_secret);
    }

    [TestMethod]
    public async Task LeavingCancelsPermissionAndIgnoresLateScore()
    {
        var permission = new TaskCompletionSource<bool>();
        var voice = Make(_ => permission.Task);
        var request = voice.HandleAsync("Record", Model);
        voice.Reset();
        permission.SetResult(true);
        await request;
        Assert.IsFalse(_mic.Started);

        var response = new TaskCompletionSource<PronunciationReport>();
        voice = Make(result: response.Task);
        await voice.HandleAsync("Azure setup", Model);
        await voice.HandleAsync("Save", Model, "example-speech", "test-key");
        foreach (var command in new[] { "Record", "Stop", "Score pronunciation" })
            await voice.HandleAsync(command, Model);
        var pending = voice.HandleAsync("Send to Azure", Model);
        Assert.AreEqual(1, _sent);
        voice.Reset();
        response.SetResult(_report);
        await pending;
        Assert.AreEqual(0, voice.History.Scores.Count);
        Assert.IsFalse(voice.Panel(true).Text.Contains("83"));
    }

    [TestMethod]
    public async Task DoesNotRecordOrPlayIntoMeetingAudio()
    {
        var voice = Make();
        bool meeting = true;
        voice.MicBusy = () => meeting;
        await voice.HandleAsync("Record", Model);
        Assert.IsFalse(_mic.Started);
        StringAssert.Contains(voice.Panel(true).Text, "Meeting");
        meeting = false;
        await voice.HandleAsync("Record", Model);
        await voice.HandleAsync("Stop", Model);
        meeting = true;
        await voice.HandleAsync("Play mine", Model);
        Assert.IsFalse(_player.IsPlaying);
        Assert.IsTrue(voice.Panel(true).Commands.Contains("Play mine"));
    }

    [TestMethod]
    public async Task DeniedPermissionAndSilentTakesAreRecoverable()
    {
        var voice = Make(_ => Task.FromResult(false));
        await voice.HandleAsync("Record", Model);
        Assert.IsFalse(_mic.Started);
        Assert.IsTrue(voice.Panel(true).Commands.Contains("Record"));
        voice = Make();
        _mic.Data = new byte[16000];
        await voice.HandleAsync("Record", Model);
        await voice.HandleAsync("Stop", Model);
        Assert.IsFalse(voice.Panel(true).Commands.Contains("Score pronunciation"));
        Assert.AreEqual(0, _sent);
    }

    [TestMethod]
    public async Task CancellingUploadKeepsPrivacyWarningAndDoesNotRestoreLateScore()
    {
        var response = new TaskCompletionSource<PronunciationReport>();
        var voice = Make(result: response.Task);
        Task Click(string command) => voice.HandleAsync(command, Model);
        await Click("Azure setup");
        await voice.HandleAsync("Save", Model, "example-speech", "test-key");
        await Click("Record");
        await Click("Stop");
        await Click("Score pronunciation");
        var pending = Click("Send to Azure");
        await Click("Cancel");
        response.SetResult(_report);
        await pending;
        StringAssert.Contains(voice.Panel(true).Text, "may have received");
        Assert.IsFalse(voice.Panel(true).Text.Contains("83"));
        await Click("Record again");
        await Click("Cancel");
        StringAssert.Contains(voice.Panel(true).Text, "may have received");
        await Click("Record again");
        await Click("Stop");
        Assert.IsFalse(voice.Panel(true).Text.Contains("may have received"));
    }

    [TestMethod]
    public async Task FailedScoringKeepsTakeAndDoesNotExposeKeyOrResponse()
    {
        var voice = Make(result: Task.FromException<PronunciationReport>(new InvalidOperationException("test-key")));
        await voice.HandleAsync("Azure setup", Model);
        await voice.HandleAsync("Save", Model, "example-speech", "test-key");
        foreach (var command in new[] { "Record", "Stop", "Score pronunciation", "Send to Azure" })
            await voice.HandleAsync(command, Model);
        Assert.AreEqual(1, _sent);
        Assert.IsFalse(voice.Panel(true).Text.Contains("test-key"));
        Assert.IsTrue(voice.Panel(true).Commands.Contains("Play mine"));
        Assert.IsTrue(voice.Panel(true).Commands.Contains("Score pronunciation"));
    }

    [TestMethod]
    public async Task TimeoutStopsAndDisconnectDoesNotLeaveRecorderRunning()
    {
        var voice = Make(timeout: _ => Task.CompletedTask);
        await voice.HandleAsync("Record", Model);
        Assert.IsTrue(_mic.Disposed);
        Assert.IsTrue(voice.Panel(true).Commands.Contains("Play mine"));
        voice = Make();
        _mic.Disposed = false;
        await voice.HandleAsync("Record", Model);
        _mic.Disconnect();
        Assert.IsTrue(_mic.Disposed);
        Assert.IsTrue(voice.Panel(true).Commands.Contains("Record"));
    }
}
