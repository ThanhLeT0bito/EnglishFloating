using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using PteFloatingSentence.Core.Pte;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows.Tests;

[TestClass, DoNotParallelize]
public class RetellFlowTests
{
    private sealed class Clock : TimeProvider
    {
        public int Seconds;
        public override long GetTimestamp() => Seconds * TimestampFrequency;
    }

    private sealed class Input : IRetellRecorder
    {
        public bool Running;
        public int Starts;
        public event Action? Interrupted;
        public void Disconnect() => Interrupted?.Invoke();
        public void Start() { Running = true; Starts++; }
        public byte[] Stop() { Running = false; return new byte[32000]; }
        public void Dispose() => Running = false;
    }

    private sealed class Player : IAudioPlayer
    {
        public bool IsPlaying { get; private set; }
        public Task PlayFileAsync(string filePath, Action onEnded, Action<Exception> onError)
        {
            Assert.IsTrue(File.Exists(filePath));
            IsPlaying = true;
            return Task.CompletedTask;
        }
        public void Stop() => IsPlaying = false;
        public void Dispose() => Stop();
    }

    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory();
    private readonly Passage _p = Catalog.Seeds.Single(p => p.Id == "urban-trees");
    private readonly Input _input = new();
    private readonly Player _player = new();
    private readonly Clock _clock = new();
    private RetellPage _page = null!;
    private PteStore Store => new(_dir.FullName);

    private void Start(int level)
    {
        _page = new RetellPage
        {
            Clock = _clock, NewRecorder = () => _input, NewPlayer = () => _player, Cue = () => { },
            Speak = (_, _) => Task.CompletedTask,
            Recognize = (_, _) => Task.FromResult("summer heat")
        };
        _page.Begin(_p, Store);
        Get<ComboBox>("Level").SelectedIndex = level - 1;
    }

    private T Get<T>(string name) => (T)_page.FindName(name);
    private void Click(string name) => Get<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    private static void Drain() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    [TestCleanup]
    public void Clean() => _dir.Delete(true);

    [STATestMethod]
    public void ListeningThenTenSecondsThenFortySecondsThenReview()
    {
        Start(5);
        Assert.AreEqual("",Get<TextBlock>("Script").Text);
        Click("Listen");
        Assert.AreEqual(Visibility.Collapsed, Get<TextBlock>("Hints").Visibility);
        _clock.Seconds = 9;
        _page.Tick();
        Assert.IsFalse(_input.Running);
        _clock.Seconds = 10;
        _page.Tick();
        Assert.IsTrue(_input.Running);
        _clock.Seconds = 50;
        _page.Tick();
        Assert.IsFalse(_input.Running);
        Assert.AreEqual("summer heat", Store.Takes(_p).Single().Transcript);
        Click("View");
        Assert.AreEqual("summer heat", Get<TextBox>("Transcript").Text);
        Click("Replay");
        Assert.IsTrue(_player.IsPlaying);
        Click("Cancel");
        Assert.IsFalse(_player.IsPlaying);
        Get<TextBox>("Transcript").Text = "regular watering";
        Click("Compare");
        Assert.AreEqual("regular watering", Store.Takes(_p).Single().Transcript);
        Click("Delete");
        Assert.AreEqual(1,Store.Takes(_p).Length);
        Click("Delete");
        Assert.AreEqual(0,Store.Takes(_p).Length);
    }

    [STATestMethod]
    public void FailedCancelledOrLatePlaybackNeverOpensMicrophone()
    {
        Start(5);
        _page.Speak = (_,_) => Task.FromException(new IOException());
        Click("Listen");
        _clock.Seconds = 10;
        _page.Tick();
        Assert.AreEqual(0,_input.Starts);
        var pending = new TaskCompletionSource();
        _page.Speak = (_,_) => pending.Task;
        Click("Listen");
        _page.Suspend();
        pending.SetResult();
        Drain();
        _clock.Seconds += 10;
        _page.Tick();
        Assert.AreEqual(0,_input.Starts);
        _page.Speak = (_,_) => Task.CompletedTask;
        Click("Listen");
        _clock.Seconds += 60;
        _page.Tick();
        Assert.AreEqual(0,_input.Starts);
    }

    [STATestMethod]
    public void TimedNeverGradesAnIncompleteLecture()
    {
        Start(5);
        var end = new TaskCompletionSource();
        _page.Speak = (_, _) => end.Task;
        Click("Listen");
        _clock.Seconds = 90;
        _page.Tick();
        end.SetResult();
        Drain();
        _clock.Seconds += 10;
        _page.Tick();
        Assert.AreEqual(0, _input.Starts);
        StringAssert.Contains(Get<TextBlock>("Status").Text, "90 seconds");
    }

    [STATestMethod]
    public void MicBusyCancelAndDeviceLoss()
    {
        Start(4);
        _page.MicBusy = () => true;
        Click("Listen");
        Assert.AreEqual(Visibility.Collapsed, Get<Button>("Record").Visibility);
        _page.MicBusy = () => false;
        Click("Listen");
        Click("Record");
        _page.Suspend();
        Assert.IsFalse(_input.Running);
        Assert.AreEqual(0,Store.Takes(_p).Length);
        Click("Listen");
        Click("Record");
        _input.Disconnect();
        Drain();
        Assert.AreEqual(1,Store.Takes(_p).Length);
        Click("Retry");
        Assert.AreEqual(1,Get<ComboBox>("Support").SelectedIndex);
    }

    [STATestMethod]
    public void CancelledTranscriptionDoesNotChangeAnotherLecture()
    {
        Start(3);
        var reply = new TaskCompletionSource<string>();
        _page.Recognize = (_,_) => reply.Task;
        Click("Listen");
        Click("Record");
        Click("Stop");
        _page.Begin(Catalog.Seeds[0],Store);
        reply.SetResult("stale");
        Drain();
        Assert.AreEqual("", Get<TextBox>("Transcript").Text);
        Assert.AreEqual("", Store.Takes(_p).Single().Transcript);
    }

    [STATestMethod]
    public void NotesAndKeywordsNeverRecord()
    {
        Start(1);
        Click("Listen");
        Get<TextBox>("Notes").Text = "summer heat";
        Click("Check");
        StringAssert.Contains(Get<TextBlock>("Feedback").Text,"1/2");
        Get<ComboBox>("Level").SelectedIndex = 1;
        Get<TextBox>("Shortcuts").Text = "rw = regular watering";
        Store.SaveShorthand(Get<TextBox>("Shortcuts").Text);
        Click("Listen");
        Get<TextBox>("Notes").Text = "rw";
        Click("Check");
        StringAssert.Contains(Get<TextBlock>("Feedback").Text,"1/3");
        Assert.AreEqual(0, _input.Starts);
    }
}
