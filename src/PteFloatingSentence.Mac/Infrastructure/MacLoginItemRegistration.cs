using System.Runtime.InteropServices;

namespace PteFloatingSentence.Mac.Infrastructure;

public enum MacLoginItemStatus { NotRegistered = 0, Enabled = 1, RequiresApproval = 2, NotFound = 3 }

public interface IMacLoginItemAccess
{
    MacLoginItemStatus GetStatus();
    void Register();
    void Unregister();
}

public sealed class MacLoginItemRegistration
{
    private readonly IMacLoginItemAccess _access;
    public MacLoginItemRegistration(IMacLoginItemAccess? access = null) => _access = access ?? new NativeLoginItemAccess();
    public MacLoginItemStatus Status => _access.GetStatus();
    public bool IsEnabled() => Status == MacLoginItemStatus.Enabled;

    public void SetEnabled(bool enabled)
    {
        var status = Status;
        if (!enabled)
        {
            if (status is MacLoginItemStatus.Enabled or MacLoginItemStatus.RequiresApproval) _access.Unregister();
            return;
        }
        if (status == MacLoginItemStatus.Enabled) return;
        if (status != MacLoginItemStatus.RequiresApproval) _access.Register();
        status = Status;
        if (status == MacLoginItemStatus.RequiresApproval)
            throw new InvalidOperationException("Allow EnglishFloating in System Settings → General → Login Items to finish enabling launch at login.");
        if (status != MacLoginItemStatus.Enabled)
            throw new InvalidOperationException("macOS could not enable launch at login. Move the app to Applications and try again.");
    }

    private sealed class NativeLoginItemAccess : IMacLoginItemAccess
    {
        private const string ObjC = "/usr/lib/libobjc.A.dylib";
        private static readonly Lazy<IntPtr> Framework = new(() => NativeLibrary.Load("/System/Library/Frameworks/ServiceManagement.framework/ServiceManagement"));

        public MacLoginItemStatus GetStatus()
        {
            if (!OperatingSystem.IsMacOS()) return MacLoginItemStatus.NotRegistered;
            using var pool = new AutoreleasePool();
            return (MacLoginItemStatus)(int)SendInteger(Service(), Selector("status"));
        }

        public void Register() => Change("registerAndReturnError:");
        public void Unregister() => Change("unregisterAndReturnError:");

        private static void Change(string selector)
        {
            if (!OperatingSystem.IsMacOS()) throw new PlatformNotSupportedException("Launch at login for this edition requires macOS.");
            using var pool = new AutoreleasePool();
            if (!SendWithError(Service(), Selector(selector), out var error))
            {
                var code = error == IntPtr.Zero ? 0 : SendInteger(error, Selector("code"));
                throw new InvalidOperationException($"macOS could not update the Login Item (code {code}). Open the app from Applications and check System Settings → Login Items.");
            }
        }

        private static IntPtr Service()
        {
            _ = Framework.Value;
            var serviceClass = GetClass("SMAppService");
            if (serviceClass == IntPtr.Zero) throw new InvalidOperationException("Login Items requires macOS 13 or newer.");
            var service = Send(serviceClass, Selector("mainAppService"));
            if (service == IntPtr.Zero) throw new InvalidOperationException("Open the packaged EnglishFloating.app to configure launch at login.");
            return service;
        }

        private sealed class AutoreleasePool : IDisposable
        {
            private readonly IntPtr _pool;
            public AutoreleasePool()
            {
                _ = Framework.Value;
                _pool = Send(GetClass("NSAutoreleasePool"), Selector("new"));
            }
            public void Dispose() { if (_pool != IntPtr.Zero) Send(_pool, Selector("drain")); }
        }

        [DllImport(ObjC, EntryPoint = "objc_getClass")] private static extern IntPtr GetClass([MarshalAs(UnmanagedType.LPUTF8Str)] string name);
        [DllImport(ObjC, EntryPoint = "sel_registerName")] private static extern IntPtr Selector([MarshalAs(UnmanagedType.LPUTF8Str)] string name);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern IntPtr Send(IntPtr receiver, IntPtr selector);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern nint SendInteger(IntPtr receiver, IntPtr selector);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")]
        [return: MarshalAs(UnmanagedType.I1)]
        private static extern bool SendWithError(IntPtr receiver, IntPtr selector, out IntPtr error);
    }
}
