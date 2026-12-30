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

/// <summary>Records up to 40 seconds of the microphone chosen for Live Transcript, or the macOS default.</summary>
public sealed class MacRetellRecorder(string? deviceUid = null) : IRetellRecorder
{
    private const int MaxBytes = 40 * 16_000 * sizeof(short);

    private readonly object _gate = new();
    private readonly byte[] _pcm = new byte[MaxBytes];
    private MacMicrophoneStream? _stream;
    private int _length;
    private bool _disposed;

    public event Action? Interrupted;

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_stream != null) return;
        lock (_gate) _length = 0;
        _stream = new MacMicrophoneStream(deviceUid, Append, () => Interrupted?.Invoke());
    }

    public byte[] Stop()
    {
        if (_stream == null) return [];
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
        // Stopping waits for the audio callback, so never hold _gate here.
        _stream?.Dispose();
        _stream = null;
    }

    private void Append(byte[] pcm)
    {
        lock (_gate)
        {
            var count = Math.Min(pcm.Length, MaxBytes - _length);
            pcm.AsSpan(0, count).CopyTo(_pcm.AsSpan(_length));
            _length += count;
        }
    }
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
        // Only the completion handler reports the answer: this process keeps seeing "not determined" when it polls.
        Task<bool> answer;
        lock (Gate)
        {
            if (_answer == null)
            {
                _answer = new(TaskCreationOptions.RunContinuationsAsynchronously);
                Request();
            }
            answer = _answer.Task;
        }
        return await answer.WaitAsync(token);
    }

    private static readonly object Gate = new();
    private static TaskCompletionSource<bool>? _answer;

    /// <summary>requestAccessForMediaType:completionHandler: with a global Objective-C block, which is never freed.</summary>
    private static unsafe void Request()
    {
        var descriptor = (nuint*)NativeMemory.AllocZeroed(2, (nuint)sizeof(nuint));
        descriptor[1] = (nuint)sizeof(Block);
        var block = (Block*)NativeMemory.AllocZeroed((nuint)sizeof(Block));
        block->Isa = NativeLibrary.GetExport(NativeLibrary.Load("/usr/lib/libSystem.B.dylib"), "_NSConcreteGlobalBlock");
        block->Flags = 1 << 28; // BLOCK_IS_GLOBAL
        block->Invoke = &Answered;
        block->Descriptor = descriptor;
        var audio = CFStringCreateWithCString(IntPtr.Zero, "soun", 0x08000100);
        try { SendRequest(objc_getClass("AVCaptureDevice"), sel_registerName("requestAccessForMediaType:completionHandler:"), audio, (IntPtr)block); }
        finally { CFRelease(audio); }
    }

    [UnmanagedCallersOnly]
    private static unsafe void Answered(Block* block, byte granted)
    {
        lock (Gate)
        {
            _answer?.TrySetResult(granted != 0);
            _answer = null;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct Block
    {
        public IntPtr Isa;
        public int Flags, Reserved;
        public delegate* unmanaged<Block*, byte, void> Invoke;
        public nuint* Descriptor;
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
    [DllImport(ObjC, EntryPoint = "objc_msgSend")]
    private static extern void SendRequest(IntPtr target, IntPtr selector, IntPtr mediaType, IntPtr handler);
    [DllImport(CoreFoundation)]
    private static extern IntPtr CFStringCreateWithCString(IntPtr allocator, string value, uint encoding);
    [DllImport(CoreFoundation)]
    private static extern void CFRelease(IntPtr value);
}
