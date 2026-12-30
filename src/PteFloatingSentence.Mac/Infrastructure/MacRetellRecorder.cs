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
