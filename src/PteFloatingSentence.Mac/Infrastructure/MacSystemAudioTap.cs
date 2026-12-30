using System.Runtime.InteropServices;
using System.Threading.Channels;
using NAudio.Wave;
using PteFloatingSentence.Windows.LiveTranscript;

namespace PteFloatingSentence.Mac.Infrastructure;

/// <summary>
/// Captures the sound of every app with a Core Audio process tap (macOS 14.2+), without muting it.
/// Without the "System Audio Recording" permission macOS delivers silence instead of an error.
/// </summary>
internal sealed class MacSystemAudioTap : IDisposable
{
    public const string DevicePrefix = "dev.englishfloating.tap.";
    private const string CoreAudio = "/System/Library/Frameworks/CoreAudio.framework/CoreAudio";
    private const string ObjC = "/usr/lib/libobjc.dylib";
    private const int FirstBufferOffset = 8;

    // The IO callback runs on a real-time thread: it only copies, and this queue does the rest.
    private readonly Channel<byte[]> _pending = Channel.CreateBounded<byte[]>(
        new BoundedChannelOptions(512) { SingleReader = true, FullMode = BoundedChannelFullMode.DropOldest });
    private readonly IoCallback _onIo; // native code keeps the pointer
    private uint _tap, _device;
    private IntPtr _proc;
    private volatile bool _running;
    private long _lastCallback = Environment.TickCount64;

    public static bool IsSupported => OperatingSystem.IsMacOSVersionAtLeast(14, 2);

    /// <summary>Time since macOS last delivered audio, including silence.</summary>
    public TimeSpan Idle => TimeSpan.FromMilliseconds(Environment.TickCount64 - Interlocked.Read(ref _lastCallback));

    /// <param name="onAudio">Called on a background thread with 16 kHz mono PCM16.</param>
    public MacSystemAudioTap(Action<byte[]> onAudio)
    {
        if (!IsSupported) throw new InvalidOperationException("Capturing sound from other apps needs macOS 14.2 or newer.");
        _onIo = OnIo;
        try
        {
            var uid = CreateTap();
            var format = MacAudioDevices.TapFormat(_tap) ?? throw new InvalidOperationException("macOS did not report the system audio format.");
            var converter = new Pcm16kConverter(WaveFormat.CreateIeeeFloatWaveFormat((int)format.SampleRate, (int)format.ChannelsPerFrame));
            using (var description = MacCoreFoundation.PropertyList($"""
                <?xml version="1.0" encoding="UTF-8"?>
                <plist version="1.0"><dict>
                <key>uid</key><string>{DevicePrefix}{Guid.NewGuid():N}</string>
                <key>name</key><string>EnglishFloating system audio</string>
                <key>private</key><integer>1</integer>
                <key>tapautostart</key><integer>1</integer>
                <key>taps</key><array><dict><key>uid</key><string>{uid}</string><key>drift</key><integer>1</integer></dict></array>
                </dict></plist>
                """))
                Check(AudioHardwareCreateAggregateDevice(description.Value, out _device));
            Check(AudioDeviceCreateIOProcID(_device, _onIo, IntPtr.Zero, out _proc));
            _running = true;
            _ = Task.Run(async () =>
            {
                await foreach (var data in _pending.Reader.ReadAllAsync())
                {
                    var pcm = converter.Convert(data);
                    if (_running && pcm.Length > 0) onAudio(pcm);
                }
            });
            Check(AudioDeviceStart(_device, _proc));
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        _running = false;
        if (_proc != IntPtr.Zero)
        {
            _ = AudioDeviceStop(_device, _proc);
            _ = AudioDeviceDestroyIOProcID(_device, _proc);
            _proc = IntPtr.Zero;
        }
        if (_device != 0) _ = AudioHardwareDestroyAggregateDevice(_device);
        if (_tap != 0) _ = AudioHardwareDestroyProcessTap(_tap);
        _device = _tap = 0;
        _pending.Writer.TryComplete();
    }

    /// <summary>Creates a private mono tap of all apps and returns its UID.</summary>
    private string CreateTap()
    {
        NativeLibrary.Load(CoreAudio);
        var pool = objc_autoreleasePoolPush();
        var description = IntPtr.Zero;
        try
        {
            var none = Send(objc_getClass("NSArray"), "array");
            description = Send(Send(objc_getClass("CATapDescription"), "alloc"), "initMonoGlobalTapButExcludeProcesses:", none);
            if (description == IntPtr.Zero) throw new InvalidOperationException("System audio capture is unavailable on this Mac.");
            Send(description, "setPrivate:", 1);
            Check(AudioHardwareCreateProcessTap(description, out _tap));
            return MacCoreFoundation.Read(Send(Send(description, "UUID"), "UUIDString"));
        }
        finally
        {
            if (description != IntPtr.Zero) Send(description, "release");
            objc_autoreleasePoolPop(pool);
        }
    }

    private int OnIo(uint device, IntPtr now, IntPtr input, IntPtr inputTime, IntPtr output, IntPtr outputTime, IntPtr client)
    {
        Interlocked.Exchange(ref _lastCallback, Environment.TickCount64);
        if (!_running || input == IntPtr.Zero || Marshal.ReadInt32(input) == 0) return 0;
        var length = Marshal.ReadInt32(input, FirstBufferOffset + 4);
        var source = Marshal.ReadIntPtr(input, FirstBufferOffset + 8);
        if (length <= 0 || source == IntPtr.Zero) return 0;
        var data = new byte[length];
        Marshal.Copy(source, data, 0, length);
        _pending.Writer.TryWrite(data);
        return 0;
    }

    private static void Check(int status)
    {
        if (status != 0) throw new InvalidOperationException($"System audio unavailable (Core Audio error {status}).");
    }

    private static IntPtr Send(IntPtr target, string selector) => objc_msgSend(target, sel_registerName(selector));
    private static IntPtr Send(IntPtr target, string selector, IntPtr argument) => objc_msgSend(target, sel_registerName(selector), argument);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int IoCallback(uint device, IntPtr now, IntPtr input, IntPtr inputTime, IntPtr output, IntPtr outputTime, IntPtr client);

    [DllImport(CoreAudio)]
    private static extern int AudioHardwareCreateProcessTap(IntPtr description, out uint tap);
    [DllImport(CoreAudio)]
    private static extern int AudioHardwareDestroyProcessTap(uint tap);
    [DllImport(CoreAudio)]
    private static extern int AudioHardwareCreateAggregateDevice(IntPtr description, out uint device);
    [DllImport(CoreAudio)]
    private static extern int AudioHardwareDestroyAggregateDevice(uint device);
    [DllImport(CoreAudio)]
    private static extern int AudioDeviceCreateIOProcID(uint device, IoCallback callback, IntPtr client, out IntPtr proc);
    [DllImport(CoreAudio)]
    private static extern int AudioDeviceDestroyIOProcID(uint device, IntPtr proc);
    [DllImport(CoreAudio)]
    private static extern int AudioDeviceStart(uint device, IntPtr proc);
    [DllImport(CoreAudio)]
    private static extern int AudioDeviceStop(uint device, IntPtr proc);
    [DllImport(ObjC)]
    private static extern IntPtr objc_getClass(string name);
    [DllImport(ObjC)]
    private static extern IntPtr sel_registerName(string name);
    [DllImport(ObjC)]
    private static extern IntPtr objc_msgSend(IntPtr target, IntPtr selector);
    [DllImport(ObjC)]
    private static extern IntPtr objc_msgSend(IntPtr target, IntPtr selector, IntPtr argument);
    [DllImport(ObjC)]
    private static extern IntPtr objc_autoreleasePoolPush();
    [DllImport(ObjC)]
    private static extern void objc_autoreleasePoolPop(IntPtr pool);
}
