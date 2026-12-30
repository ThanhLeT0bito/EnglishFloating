using System.Runtime.InteropServices;

namespace PteFloatingSentence.Mac.Infrastructure;

/// <summary>Streams a microphone as 16 kHz mono PCM16 with an Audio Queue, which converts the format itself.</summary>
internal sealed class MacMicrophoneStream : IDisposable
{
    private const string AudioToolbox = "/System/Library/Frameworks/AudioToolbox.framework/AudioToolbox";
    private const int SampleRate = 16_000;
    private const int BufferBytes = SampleRate * sizeof(short) / 20; // 50 ms
    private const uint LinearPcm = 0x6C70636D; // 'lpcm'
    private const uint SignedPacked = 4 | 8;
    private const uint IsRunningProperty = 0x6171726E; // 'aqrn'
    private const uint CurrentDeviceProperty = 0x61716364; // 'aqcd'
    private const int DataPointerOffset = 8;
    private const int DataSizeOffset = 16;

    private readonly Action<byte[]> _onAudio;
    private readonly Action _onInterrupted;
    // Native code keeps these pointers, so the delegates must live as long as the stream.
    private readonly InputCallback _onInput;
    private readonly PropertyCallback _onRunningChanged;
    private IntPtr _queue;
    private volatile bool _running;

    /// <param name="deviceUid">Null, or a device that is gone, uses the macOS default input.</param>
    /// <param name="onAudio">Called on an audio thread.</param>
    /// <param name="onInterrupted">The input device went away. Called once on a background thread.</param>
    public MacMicrophoneStream(string? deviceUid, Action<byte[]> onAudio, Action onInterrupted)
    {
        _onAudio = onAudio;
        _onInterrupted = onInterrupted;
        _onInput = OnInput;
        _onRunningChanged = OnRunningChanged;
        var format = new MacAudioFormat
        {
            SampleRate = SampleRate, FormatId = LinearPcm, FormatFlags = SignedPacked,
            BytesPerPacket = 2, FramesPerPacket = 1, BytesPerFrame = 2, ChannelsPerFrame = 1, BitsPerChannel = 16
        };
        Check(AudioQueueNewInput(ref format, _onInput, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, out _queue));
        try
        {
            if (!string.IsNullOrEmpty(deviceUid))
            {
                using var uid = MacCoreFoundation.String(deviceUid);
                var value = uid.Value;
                _ = AudioQueueSetProperty(_queue, CurrentDeviceProperty, ref value, (uint)IntPtr.Size);
            }
            _running = true;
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
            Dispose();
            throw;
        }
    }

    /// <summary>Waits for running callbacks, so callers must not hold a lock that the audio callback takes.</summary>
    public void Dispose()
    {
        _running = false;
        var queue = Interlocked.Exchange(ref _queue, IntPtr.Zero);
        if (queue == IntPtr.Zero) return;
        _ = AudioQueueStop(queue, 1);
        _ = AudioQueueDispose(queue, 1);
    }

    private void OnInput(IntPtr user, IntPtr queue, IntPtr buffer, IntPtr time, uint packets, IntPtr descriptions)
    {
        if (!_running) return;
        var pcm = new byte[Marshal.ReadInt32(buffer, DataSizeOffset)];
        if (pcm.Length > 0)
        {
            Marshal.Copy(Marshal.ReadIntPtr(buffer, DataPointerOffset), pcm, 0, pcm.Length);
            _onAudio(pcm);
        }
        _ = AudioQueueEnqueueBuffer(queue, buffer, 0, IntPtr.Zero);
    }

    private void OnRunningChanged(IntPtr user, IntPtr queue, uint property)
    {
        uint size = sizeof(uint);
        if (AudioQueueGetProperty(queue, property, out var running, ref size) != 0 || running != 0 || !_running) return;
        _running = false;
        // Leave the audio thread first: the handler stops this queue.
        ThreadPool.QueueUserWorkItem(_ => _onInterrupted());
    }

    private static void Check(int status)
    {
        if (status != 0) throw new InvalidOperationException($"Microphone unavailable (Core Audio error {status}).");
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void InputCallback(IntPtr user, IntPtr queue, IntPtr buffer, IntPtr time, uint packets, IntPtr descriptions);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void PropertyCallback(IntPtr user, IntPtr queue, uint property);

    [DllImport(AudioToolbox)]
    private static extern int AudioQueueNewInput(ref MacAudioFormat format, InputCallback callback, IntPtr user, IntPtr runLoop, IntPtr mode, uint flags, out IntPtr queue);
    [DllImport(AudioToolbox)]
    private static extern int AudioQueueAllocateBuffer(IntPtr queue, uint size, out IntPtr buffer);
    [DllImport(AudioToolbox)]
    private static extern int AudioQueueEnqueueBuffer(IntPtr queue, IntPtr buffer, uint count, IntPtr descriptions);
    [DllImport(AudioToolbox)]
    private static extern int AudioQueueAddPropertyListener(IntPtr queue, uint property, PropertyCallback callback, IntPtr user);
    [DllImport(AudioToolbox)]
    private static extern int AudioQueueGetProperty(IntPtr queue, uint property, out uint value, ref uint size);
    [DllImport(AudioToolbox)]
    private static extern int AudioQueueSetProperty(IntPtr queue, uint property, ref IntPtr value, uint size);
    [DllImport(AudioToolbox)]
    private static extern int AudioQueueStart(IntPtr queue, IntPtr time);
    [DllImport(AudioToolbox)]
    private static extern int AudioQueueStop(IntPtr queue, byte immediate);
    [DllImport(AudioToolbox)]
    private static extern int AudioQueueDispose(IntPtr queue, byte immediate);
}
