using System.Runtime.InteropServices;
using System.Text;
using PteFloatingSentence.Windows.LiveTranscript;

namespace PteFloatingSentence.Mac.Infrastructure;

/// <summary>AudioStreamBasicDescription.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct MacAudioFormat
{
    public double SampleRate;
    public uint FormatId, FormatFlags, BytesPerPacket, FramesPerPacket, BytesPerFrame, ChannelsPerFrame, BitsPerChannel, Reserved;
}

internal static class MacCoreFoundation
{
    private const string Library = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const uint Utf8 = 0x08000100;

    /// <summary>An owned Core Foundation object.</summary>
    public sealed class Reference(IntPtr value) : IDisposable
    {
        public IntPtr Value { get; } = value != IntPtr.Zero ? value : throw new InvalidOperationException("macOS could not create an audio request.");
        public void Dispose() => CFRelease(Value);
    }

    public static Reference String(string value) => new(CFStringCreateWithCString(IntPtr.Zero, value, Utf8));

    /// <summary>Builds a CFDictionary from property list XML.</summary>
    public static Reference PropertyList(string xml)
    {
        var bytes = Encoding.UTF8.GetBytes(xml);
        using var data = new Reference(CFDataCreate(IntPtr.Zero, bytes, bytes.Length));
        return new(CFPropertyListCreateWithData(IntPtr.Zero, data.Value, 0, IntPtr.Zero, IntPtr.Zero));
    }

    public static string Read(IntPtr text)
    {
        var buffer = new byte[1024];
        return CFStringGetCString(text, buffer, buffer.Length, Utf8) != 0
            ? Encoding.UTF8.GetString(buffer, 0, Array.IndexOf(buffer, (byte)0)) : "";
    }

    [DllImport(Library)]
    private static extern IntPtr CFStringCreateWithCString(IntPtr allocator, [MarshalAs(UnmanagedType.LPUTF8Str)] string value, uint encoding);
    [DllImport(Library)]
    private static extern byte CFStringGetCString(IntPtr text, byte[] buffer, nint size, uint encoding);
    [DllImport(Library)]
    private static extern IntPtr CFDataCreate(IntPtr allocator, byte[] data, nint length);
    [DllImport(Library)]
    private static extern IntPtr CFPropertyListCreateWithData(IntPtr allocator, IntPtr data, nuint options, IntPtr format, IntPtr error);
    [DllImport(Library)]
    private static extern void CFRelease(IntPtr value);
}

/// <summary>Reads Core Audio object properties. Listing devices needs no permission.</summary>
internal static class MacAudioDevices
{
    private const string CoreAudio = "/System/Library/Frameworks/CoreAudio.framework/CoreAudio";
    private const uint SystemObject = 1;

    public static IReadOnlyList<AudioDeviceInfo> Inputs()
    {
        var found = new List<AudioDeviceInfo>();
        var devices = new Address("dev#");
        if (AudioObjectGetPropertyDataSize(SystemObject, ref devices, 0, IntPtr.Zero, out var size) != 0) return found;
        var ids = new uint[size / sizeof(uint)];
        if (ids.Length == 0 || AudioObjectGetPropertyData(SystemObject, ref devices, 0, IntPtr.Zero, ref size, ids) != 0) return found;
        foreach (var id in ids.Take((int)(size / sizeof(uint))))
        {
            var streams = new Address("stm#", "inpt");
            if (AudioObjectGetPropertyDataSize(id, ref streams, 0, IntPtr.Zero, out var streamBytes) != 0 || streamBytes == 0) continue;
            var uid = Text(id, "uid ");
            if (uid.Length > 0 && !uid.StartsWith(MacSystemAudioTap.DevicePrefix, StringComparison.Ordinal))
                found.Add(new AudioDeviceInfo(uid, Text(id, "lnam")));
        }
        return found;
    }

    /// <summary>0 when the Mac has no output device.</summary>
    public static uint DefaultOutput()
    {
        var address = new Address("dOut");
        uint size = sizeof(uint);
        return AudioObjectGetPropertyData(SystemObject, ref address, 0, IntPtr.Zero, ref size, out uint id) == 0 ? id : 0;
    }

    public static MacAudioFormat? TapFormat(uint tap)
    {
        var address = new Address("tfmt");
        var size = (uint)Marshal.SizeOf<MacAudioFormat>();
        return AudioObjectGetPropertyData(tap, ref address, 0, IntPtr.Zero, ref size, out MacAudioFormat format) == 0 ? format : null;
    }

    private static string Text(uint id, string selector)
    {
        var address = new Address(selector);
        var size = (uint)IntPtr.Size;
        if (AudioObjectGetPropertyData(id, ref address, 0, IntPtr.Zero, ref size, out IntPtr value) != 0 || value == IntPtr.Zero) return "";
        using var owned = new MacCoreFoundation.Reference(value);
        return MacCoreFoundation.Read(value);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Address(string selector, string scope = "glob")
    {
        public uint Selector = Code(selector), Scope = Code(scope), Element = 0;
        private static uint Code(string text) => (uint)(text[0] << 24 | text[1] << 16 | text[2] << 8 | text[3]);
    }

    [DllImport(CoreAudio)]
    private static extern int AudioObjectGetPropertyDataSize(uint id, ref Address address, uint qualifierSize, IntPtr qualifier, out uint size);
    [DllImport(CoreAudio)]
    private static extern int AudioObjectGetPropertyData(uint id, ref Address address, uint qualifierSize, IntPtr qualifier, ref uint size, [Out] uint[] data);
    [DllImport(CoreAudio)]
    private static extern int AudioObjectGetPropertyData(uint id, ref Address address, uint qualifierSize, IntPtr qualifier, ref uint size, out uint data);
    [DllImport(CoreAudio)]
    private static extern int AudioObjectGetPropertyData(uint id, ref Address address, uint qualifierSize, IntPtr qualifier, ref uint size, out IntPtr data);
    [DllImport(CoreAudio)]
    private static extern int AudioObjectGetPropertyData(uint id, ref Address address, uint qualifierSize, IntPtr qualifier, ref uint size, out MacAudioFormat data);
}
