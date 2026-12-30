using System.Runtime.InteropServices;

namespace PteFloatingSentence.Mac.Infrastructure;

public interface IRetellRecorder : IDisposable
{
    /// <summary>The input device went away while recording. Raised on a background thread.</summary>
    event Action? Interrupted;
    void Start();

    /// <summary>Returns the current take as 16 kHz mono PCM16, or empty if already stopped.</summary>
    byte[] Stop();
}

/// <summary>Records the default microphone with an Audio Queue, which converts to 16 kHz mono PCM16 itself.</summary>
public sealed class MacRetellRecorder : IRetellRecorder
{
    private const string AudioToolbox = "/System/Library/Frameworks/AudioToolbox.framework/AudioToolbox";
    private const int SampleRate = 16_000;
    private const int MaxBytes = 40 * SampleRate * sizeof(short);
    private const int BufferBytes = SampleRate * sizeof(short) / 20; // 50 ms
    private const uint LinearPcm = 0x6C70636D; // 'lpcm'
    private const uint SignedPacked = 4 | 8;
    private const uint IsRunningProperty = 0x6171726E; // 'aqrn'
    private const int DataPointerOffset = 8;
    private const int DataSizeOffset = 16;

    private readonly object _gate = new();
    private readonly byte[] _pcm = new byte[MaxBytes];
    // Native code keeps these pointers, so the delegates must live as long as the recorder.
    private readonly InputCallback _onInput;
    private readonly PropertyCallback _onRunningChanged;
    private int _length;
    private IntPtr _queue;
    private bool _recording;
    private bool _disposed;

    public event Action? Interrupted;

    public MacRetellRecorder()
    {
        _onInput = OnInput;
        _onRunningChanged = OnRunningChanged;
    }

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_queue != IntPtr.Zero) return;
        var format = new StreamDescription
        {
            SampleRate = SampleRate, FormatId = LinearPcm, FormatFlags = SignedPacked,
            BytesPerPacket = 2, FramesPerPacket = 1, BytesPerFrame = 2, ChannelsPerFrame = 1, BitsPerChannel = 16
        };
        Check(AudioQueueNewInput(ref format, _onInput, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, out _queue));
        try
        {
            lock (_gate) { _length = 0; _recording = true; }
            for (var i = 0; i < 4; i++)
            {
                Check(AudioQueueAllocateBuffer(_queue, BufferBytes, out var buffer));
                Check(AudioQueueEnqueueBuffer(_queue, buffer, 0, IntPtr.Zero));
            }
            Check(AudioQueueAddPropertyListener(_queue, IsRunningProperty, _onRunningChanged, IntPtr.Zero));
            Check(AudioQueueStart(_queue, IntPtr.Zero));
        }
        catch
        {
            Release();
            throw;
        }
    }

    public byte[] Stop()
    {
        if (_queue == IntPtr.Zero) return [];
        Release();
        lock (_gate) return _pcm[.._length];
    }

    public void Dispose()
    {
        _disposed = true;
        Release();
    }

    private void Release()
    {
        lock (_gate) _recording = false;
        var queue = _queue;
        _queue = IntPtr.Zero;
        if (queue == IntPtr.Zero) return;
        // A synchronous stop waits for callbacks, so never hold _gate here.
        _ = AudioQueueStop(queue, 1);
        _ = AudioQueueDispose(queue, 1);
    }

    private void OnInput(IntPtr user, IntPtr queue, IntPtr buffer, IntPtr time, uint packets, IntPtr descriptions)
    {
        lock (_gate)
        {
            if (!_recording) return;
            var count = Math.Min(Marshal.ReadInt32(buffer, DataSizeOffset), MaxBytes - _length);
            if (count > 0)
            {
                Marshal.Copy(Marshal.ReadIntPtr(buffer, DataPointerOffset), _pcm, _length, count);
                _length += count;
            }
        }
        _ = AudioQueueEnqueueBuffer(queue, buffer, 0, IntPtr.Zero);
    }

    private void OnRunningChanged(IntPtr user, IntPtr queue, uint property)
    {
        uint size = sizeof(uint);
        if (AudioQueueGetProperty(queue, property, out var running, ref size) != 0 || running != 0) return;
        lock (_gate)
        {
            if (!_recording) return;
            _recording = false;
        }
        // Leave the audio thread first: the handler stops this queue.
        ThreadPool.QueueUserWorkItem(_ => Interrupted?.Invoke());
    }

    private static void Check(int status)
    {
        if (status != 0) throw new InvalidOperationException($"Microphone unavailable (Core Audio error {status}).");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct StreamDescription
    {
        public double SampleRate;
        public uint FormatId, FormatFlags, BytesPerPacket, FramesPerPacket, BytesPerFrame, ChannelsPerFrame, BitsPerChannel, Reserved;
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void InputCallback(IntPtr user, IntPtr queue, IntPtr buffer, IntPtr time, uint packets, IntPtr descriptions);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void PropertyCallback(IntPtr user, IntPtr queue, uint property);

    [DllImport(AudioToolbox)]
    private static extern int AudioQueueNewInput(ref StreamDescription format, InputCallback callback, IntPtr user, IntPtr runLoop, IntPtr mode, uint flags, out IntPtr queue);
    [DllImport(AudioToolbox)]
    private static extern int AudioQueueAllocateBuffer(IntPtr queue, uint size, out IntPtr buffer);
    [DllImport(AudioToolbox)]
    private static extern int AudioQueueEnqueueBuffer(IntPtr queue, IntPtr buffer, uint count, IntPtr descriptions);
    [DllImport(AudioToolbox)]
    private static extern int AudioQueueAddPropertyListener(IntPtr queue, uint property, PropertyCallback callback, IntPtr user);
    [DllImport(AudioToolbox)]
    private static extern int AudioQueueGetProperty(IntPtr queue, uint property, out uint value, ref uint size);
    [DllImport(AudioToolbox)]
    private static extern int AudioQueueStart(IntPtr queue, IntPtr time);
    [DllImport(AudioToolbox)]
    private static extern int AudioQueueStop(IntPtr queue, byte immediate);
    [DllImport(AudioToolbox)]
    private static extern int AudioQueueDispose(IntPtr queue, byte immediate);
}

/// <summary>macOS microphone permission. Without it recordings are silent instead of failing.</summary>
public static class MacMicrophoneAccess
{
    private const string ObjC = "/usr/lib/libobjc.dylib";
    private const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const nint NotDetermined = 0;
    private const nint Authorized = 3;

    /// <summary>Shows the system prompt on first use and waits for the answer. False when access is off.</summary>
    public static async Task<bool> EnsureAsync(CancellationToken token)
    {
        var status = Status();
        if (status != NotDetermined) return status == Authorized;
        using var primer = new MacRetellRecorder();
        // Opening the input is what makes macOS ask.
        await Task.Run(primer.Start, token);
        while ((status = Status()) == NotDetermined) await Task.Delay(200, token);
        return status == Authorized;
    }

    private static nint Status()
    {
        NativeLibrary.Load("/System/Library/Frameworks/AVFoundation.framework/AVFoundation");
        var audio = CFStringCreateWithCString(IntPtr.Zero, "soun", 0x08000100); // AVMediaTypeAudio, UTF-8
        try { return Send(objc_getClass("AVCaptureDevice"), sel_registerName("authorizationStatusForMediaType:"), audio); }
        finally { CFRelease(audio); }
    }

    [DllImport(ObjC)]
    private static extern IntPtr objc_getClass(string name);
    [DllImport(ObjC)]
    private static extern IntPtr sel_registerName(string name);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")]
    private static extern nint Send(IntPtr target, IntPtr selector, IntPtr argument);
    [DllImport(CoreFoundation)]
    private static extern IntPtr CFStringCreateWithCString(IntPtr allocator, string value, uint encoding);
    [DllImport(CoreFoundation)]
    private static extern void CFRelease(IntPtr value);
}
