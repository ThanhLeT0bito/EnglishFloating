using System.IO;
using NAudio.Wave;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows.Tests;

[TestClass]
public sealed class NAudioPlayerTests
{
    private readonly List<FakeDevice> _devices = [];
    private int _ended;
    private Exception? _error;
    private ManualResetEventSlim? _initGate;

    private NAudioPlayer CreatePlayer(Func<string, WaveStream>? openFile = null) =>
        new(() =>
        {
            var device = new FakeDevice { InitGate = _initGate };
            _devices.Add(device);
            return device;
        }, openFile ?? (_ => Speech()));

    private static WaveStream Speech(int bytes = 4800) =>
        new RawSourceWaveStream(new MemoryStream(new byte[bytes]), NAudioPlayer.SpeechFormat);

    private Task PlayAsync(NAudioPlayer player, string path = "a.mp3") =>
        player.PlayFileAsync(path, () => _ended++, error => _error = error);

    [TestMethod]
    public async Task Play_OpensTheDeviceOnce_AndReportsTheEnd()
    {
        using var player = CreatePlayer();

        await PlayAsync(player);

        var device = _devices.Single();
        Assert.AreEqual(1, device.InitCalls);
        Assert.AreEqual(1, device.PlayCalls);
        Assert.IsTrue(player.IsPlaying);
        Assert.AreEqual(4800, device.ReadToEnd());

        device.RaiseStopped();

        Assert.AreEqual(1, _ended);
        Assert.IsNull(_error);
        Assert.IsFalse(player.IsPlaying);
    }

    [TestMethod]
    public async Task SecondPlay_ReusesTheOpenDevice()
    {
        using var player = CreatePlayer();
        await PlayAsync(player);
        _devices[0].ReadToEnd();
        _devices[0].RaiseStopped();

        await PlayAsync(player, "b.mp3");

        Assert.AreEqual(1, _devices.Count, "the device stays open between sounds");
        Assert.AreEqual(1, _devices[0].InitCalls);
        Assert.AreEqual(2, _devices[0].PlayCalls);
        Assert.AreEqual(4800, _devices[0].ReadToEnd());
    }

    [TestMethod]
    public async Task Warm_OpensTheDeviceBeforeTheFirstPlay()
    {
        using var player = CreatePlayer();

        player.Warm();
        player.Warm();
        await PlayAsync(player);

        Assert.AreEqual(1, _devices.Count);
        Assert.AreEqual(1, _devices[0].InitCalls);
        Assert.AreEqual(1, _devices[0].PlayCalls);
    }

    [TestMethod]
    public async Task Stop_SilencesWithoutReportingAnEnd_AndKeepsTheDevice()
    {
        using var player = CreatePlayer();
        await PlayAsync(player);

        player.Stop();

        var device = _devices.Single();
        Assert.AreEqual(1, device.StopCalls);
        Assert.AreEqual(0, device.ReadToEnd(), "the file is released on stop");
        Assert.AreEqual(0, _ended);
        Assert.IsFalse(player.IsPlaying);
        Assert.IsFalse(device.Disposed);
    }

    [TestMethod]
    public async Task PlayWhileTheDeviceIsStillStopping_StartsWhenItHasStopped()
    {
        using var player = CreatePlayer();
        await PlayAsync(player);
        var device = _devices.Single();
        device.RaiseStoppedOnStop = false; // like WaveOutEvent: the stop is confirmed a moment later

        player.Stop();
        await PlayAsync(player, "b.mp3");

        Assert.AreEqual(1, device.PlayCalls, "a device that is still stopping must not be started again");

        device.RaiseStopped();

        Assert.AreEqual(2, device.PlayCalls);
        Assert.IsTrue(player.IsPlaying);
        Assert.AreEqual(4800, device.ReadToEnd());
        device.RaiseStopped();
        Assert.AreEqual(1, _ended);
    }

    [TestMethod]
    public async Task NewPlay_ReplacesTheCurrentSound_AndOnlyTheNewOneReportsItsEnd()
    {
        using var player = CreatePlayer();
        var firstEnded = 0;
        await player.PlayFileAsync("a.mp3", () => firstEnded++, _ => { });

        await PlayAsync(player, "b.mp3");
        _devices[0].ReadToEnd();
        _devices[0].RaiseStopped();

        Assert.AreEqual(0, firstEnded);
        Assert.AreEqual(1, _ended);
    }

    [TestMethod]
    public async Task DeviceError_ReportsIt_AndTheNextPlayOpensANewDevice()
    {
        using var player = CreatePlayer();
        await PlayAsync(player);

        _devices[0].RaiseStopped(new InvalidOperationException("device removed"));

        Assert.AreEqual("device removed", _error?.Message);
        Assert.IsFalse(player.IsPlaying);
        Assert.IsTrue(_devices[0].Disposed);
        Assert.IsFalse(_devices[0].HasSubscribers);

        await PlayAsync(player, "b.mp3");

        Assert.AreEqual(2, _devices.Count);
        Assert.AreEqual(1, _devices[1].PlayCalls);
    }

    [TestMethod]
    public async Task UnreadableFile_ReportsTheError_AndKeepsTheDevice()
    {
        var broken = false;
        using var player = CreatePlayer(_ => broken ? throw new InvalidDataException("not an mp3") : Speech());
        await PlayAsync(player);
        broken = true;

        await PlayAsync(player, "broken.mp3");

        Assert.AreEqual("not an mp3", _error?.Message);
        Assert.IsFalse(player.IsPlaying);
        Assert.IsFalse(_devices.Single().Disposed);
    }

    [TestMethod]
    public async Task Dispose_ClosesTheDevice_RemovesItsHandler_AndIgnoresLateEvents()
    {
        var player = CreatePlayer();
        await PlayAsync(player);
        var device = _devices.Single();

        player.Dispose();
        device.RaiseStopped();

        Assert.IsTrue(device.Disposed);
        Assert.IsFalse(device.HasSubscribers);
        Assert.AreEqual(0, _ended);
        Assert.IsFalse(player.IsPlaying);
        await Assert.ThrowsExceptionAsync<ObjectDisposedException>(() => PlayAsync(player));
    }

    [TestMethod]
    public async Task DisposeWhileTheDeviceIsOpening_ClosesItWhenTheOpenFinishes()
    {
        var player = CreatePlayer();
        using var gate = new ManualResetEventSlim();
        _initGate = gate;
        try
        {
            var playing = PlayAsync(player);
            var device = _devices.Single();

            player.Dispose();
            gate.Set();
            await playing;

            Assert.IsTrue(device.Disposed);
            Assert.IsFalse(device.HasSubscribers);
            Assert.AreEqual(0, device.PlayCalls);
            Assert.AreEqual(0, _ended);
            Assert.IsNull(_error);
        }
        finally
        {
            _initGate = null;
        }
    }

    [TestMethod]
    public async Task StopWhileTheDeviceIsOpening_PlaysNothing()
    {
        using var player = CreatePlayer();
        using var gate = new ManualResetEventSlim();
        _initGate = gate;
        try
        {
            var playing = PlayAsync(player);
            player.Stop();
            gate.Set();
            await playing;

            Assert.AreEqual(0, _devices.Single().PlayCalls);
            Assert.IsFalse(player.IsPlaying);
            Assert.AreEqual(0, _devices.Single().ReadToEnd(), "the unused file is closed");
        }
        finally
        {
            _initGate = null;
        }
    }

    private sealed class FakeDevice : IWavePlayer
    {
        public ManualResetEventSlim? InitGate { get; init; }

        private IWaveProvider? _source;
        public int InitCalls { get; private set; }
        public int PlayCalls { get; private set; }
        public int StopCalls { get; private set; }
        public bool Disposed { get; private set; }
        public bool RaiseStoppedOnStop { get; set; } = true;
        public bool HasSubscribers => PlaybackStopped is not null;
        public PlaybackState PlaybackState { get; private set; } = PlaybackState.Stopped;
        public float Volume { get; set; } = 1f;
        public WaveFormat OutputWaveFormat => _source?.WaveFormat ?? NAudioPlayer.SpeechFormat;
        public event EventHandler<StoppedEventArgs>? PlaybackStopped;

        public void Init(IWaveProvider waveProvider)
        {
            InitGate?.Wait(TimeSpan.FromSeconds(5));
            InitCalls++;
            _source = waveProvider;
        }

        public void Play()
        {
            PlayCalls++;
            PlaybackState = PlaybackState.Playing;
        }

        public void Pause() => PlaybackState = PlaybackState.Paused;

        public void Stop()
        {
            StopCalls++;
            if (PlaybackState == PlaybackState.Stopped) return;
            PlaybackState = PlaybackState.Stopped;
            if (RaiseStoppedOnStop) PlaybackStopped?.Invoke(this, new StoppedEventArgs());
        }

        public void RaiseStopped(Exception? error = null)
        {
            PlaybackState = PlaybackState.Stopped;
            PlaybackStopped?.Invoke(this, new StoppedEventArgs(error));
        }

        /// <summary>Reads what the device would play until the source says it has no more.</summary>
        public int ReadToEnd()
        {
            if (_source is null) return 0;
            var buffer = new byte[1024];
            var total = 0;
            for (int read; (read = _source.Read(buffer, 0, buffer.Length)) > 0;) total += read;
            return total;
        }

        public void Dispose()
        {
            Disposed = true;
        }
    }
}
