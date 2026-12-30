using System.Runtime.InteropServices;
using Avalonia.Controls;

namespace PteFloatingSentence.Mac;

/// <summary>
/// Lets floating overlays follow the user across desktops (Spaces) and appear beside full-screen apps.
/// Avalonia's Topmost only raises the window level; Space membership is an NSWindow collection behavior.
/// </summary>
public static class MacWindowSpaces
{
    // NSWindowCollectionBehaviorCanJoinAllSpaces | NSWindowCollectionBehaviorFullScreenAuxiliary
    public const nuint OverlayCollectionBehavior = (1u << 0) | (1u << 8);

    public static void Attach(Window window)
    {
        if (!OperatingSystem.IsMacOS()) return;
        window.Opened += (_, _) => Apply(window);
    }

    public static void Apply(Window window)
    {
        if (!OperatingSystem.IsMacOS()) return;
        try
        {
            var handle = window.TryGetPlatformHandle();
            if (handle is null || handle.Handle == IntPtr.Zero ||
                !string.Equals(handle.HandleDescriptor, "NSWindow", StringComparison.Ordinal)) return;
            SetCollectionBehavior(handle.Handle, Selector("setCollectionBehavior:"), OverlayCollectionBehavior);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            // Overlay still works on the current Space; nothing else to do.
        }
    }

    private const string ObjC = "/usr/lib/libobjc.A.dylib";
    [DllImport(ObjC, EntryPoint = "sel_registerName")] private static extern IntPtr Selector([MarshalAs(UnmanagedType.LPUTF8Str)] string name);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern void SetCollectionBehavior(IntPtr receiver, IntPtr selector, nuint behavior);
}
