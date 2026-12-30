using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace PteFloatingSentence.Mac.Infrastructure;

public interface IMacKeychainAccess
{
    int Read(out byte[]? data);
    int Write(byte[] data);
    int Delete();
}

public sealed class MacKeychainApiKeyStore
{
    private readonly IMacKeychainAccess _access;
    public const string GeminiAccount = "gemini-api-key";
    public const string GroqAccount = "groq-api-key";
    public const string ClaudeAccount = "claude-api-key";
    public const string DeepgramAccount = "deepgram-api-key";

    /// <param name="account">One Keychain item per AI provider; the default keeps the original Gemini item.</param>
    public MacKeychainApiKeyStore(IMacKeychainAccess? access = null, string account = GeminiAccount) =>
        _access = access ?? new NativeKeychainAccess(account);

    public string? Load()
    {
        var status = _access.Read(out var bytes);
        try
        {
            if (status == -25300) return null;
            Check(status);
            return bytes is null ? null : Encoding.UTF8.GetString(bytes);
        }
        finally { if (bytes is not null) CryptographicOperations.ZeroMemory(bytes); }
    }

    public void Save(string key)
    {
        if (string.IsNullOrWhiteSpace(key)) { Clear(); return; }
        var bytes = Encoding.UTF8.GetBytes(key.Trim());
        try { Check(_access.Write(bytes)); }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    public void Clear()
    {
        var status = _access.Delete();
        if (status != -25300) Check(status);
    }

    private static void Check(int status)
    {
        if (status != 0) throw new InvalidOperationException($"Keychain could not complete the operation (status {status}). Check Keychain access and try again.");
    }

    // Use Security.framework directly so credentials never appear in process arguments or files.
    private sealed class NativeKeychainAccess(string accountName) : IMacKeychainAccess
    {
        private const string Security = "/System/Library/Frameworks/Security.framework/Security";
        private const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
        private static readonly Lazy<IntPtr> SecurityLibrary = new(() => NativeLibrary.Load(Security));
        private static readonly Lazy<IntPtr> CoreLibrary = new(() => NativeLibrary.Load(CoreFoundation));
        private static IntPtr Key(string name) => Marshal.ReadIntPtr(NativeLibrary.GetExport(SecurityLibrary.Value, name));

        public int Read(out byte[]? data)
        {
            data = null;
            if (!OperatingSystem.IsMacOS()) return -25300;
            using var query = Identity();
            var trueValue = Marshal.ReadIntPtr(NativeLibrary.GetExport(CoreLibrary.Value, "kCFBooleanTrue"));
            CFDictionarySetValue(query.Value, Key("kSecReturnData"), trueValue);
            CFDictionarySetValue(query.Value, Key("kSecMatchLimit"), Key("kSecMatchLimitOne"));
            var status = SecItemCopyMatching(query.Value, out var result);
            if (result != IntPtr.Zero)
            {
                using var ownedResult = new CfReference(result);
                if (status == 0)
                {
                    var length = CFDataGetLength(result);
                    if (length < 0 || length > 65536) throw new InvalidOperationException("Keychain returned an invalid credential.");
                    data = new byte[(int)length];
                    if (length > 0) Marshal.Copy(CFDataGetBytePtr(result), data, 0, data.Length);
                }
            }
            return status;
        }

        public int Write(byte[] data)
        {
            EnsureMac();
            using var value = new CfReference(CFDataCreate(IntPtr.Zero, data, data.Length));
            using var add = Identity();
            CFDictionarySetValue(add.Value, Key("kSecValueData"), value.Value);
            var status = SecItemAdd(add.Value, IntPtr.Zero);
            if (status != -25299) return status;
            using var query = Identity();
            using var attributes = Dictionary();
            CFDictionarySetValue(attributes.Value, Key("kSecValueData"), value.Value);
            return SecItemUpdate(query.Value, attributes.Value);
        }

        public int Delete()
        {
            EnsureMac();
            using var query = Identity();
            return SecItemDelete(query.Value);
        }

        private static void EnsureMac()
        {
            if (!OperatingSystem.IsMacOS()) throw new PlatformNotSupportedException("API key storage for this edition requires macOS Keychain.");
        }

        private CfReference Identity()
        {
            var query = Dictionary();
            try
            {
                using var service = new CfReference(CFStringCreateWithCString(IntPtr.Zero, "dev.englishfloating.desktop", 0x08000100));
                using var account = new CfReference(CFStringCreateWithCString(IntPtr.Zero, accountName, 0x08000100));
                CFDictionarySetValue(query.Value, Key("kSecClass"), Key("kSecClassGenericPassword"));
                CFDictionarySetValue(query.Value, Key("kSecAttrService"), service.Value);
                CFDictionarySetValue(query.Value, Key("kSecAttrAccount"), account.Value);
                return query;
            }
            catch { query.Dispose(); throw; }
        }

        private static CfReference Dictionary() => new(CFDictionaryCreateMutable(IntPtr.Zero, 0,
            NativeLibrary.GetExport(CoreLibrary.Value, "kCFTypeDictionaryKeyCallBacks"),
            NativeLibrary.GetExport(CoreLibrary.Value, "kCFTypeDictionaryValueCallBacks")));

        private sealed class CfReference(IntPtr value) : IDisposable
        {
            public IntPtr Value { get; } = value != IntPtr.Zero ? value : throw new InvalidOperationException("Could not allocate a Keychain request.");
            public void Dispose() => CFRelease(Value);
        }

        [DllImport(Security)] private static extern int SecItemCopyMatching(IntPtr query, out IntPtr result);
        [DllImport(Security)] private static extern int SecItemAdd(IntPtr attributes, IntPtr result);
        [DllImport(Security)] private static extern int SecItemUpdate(IntPtr query, IntPtr attributes);
        [DllImport(Security)] private static extern int SecItemDelete(IntPtr query);
        [DllImport(CoreFoundation)] private static extern IntPtr CFDictionaryCreateMutable(IntPtr allocator, nint capacity, IntPtr keyCallbacks, IntPtr valueCallbacks);
        [DllImport(CoreFoundation)] private static extern void CFDictionarySetValue(IntPtr dictionary, IntPtr key, IntPtr value);
        [DllImport(CoreFoundation)] private static extern IntPtr CFStringCreateWithCString(IntPtr allocator, [MarshalAs(UnmanagedType.LPUTF8Str)] string value, uint encoding);
        [DllImport(CoreFoundation)] private static extern IntPtr CFDataCreate(IntPtr allocator, byte[] data, nint length);
        [DllImport(CoreFoundation)] private static extern nint CFDataGetLength(IntPtr data);
        [DllImport(CoreFoundation)] private static extern IntPtr CFDataGetBytePtr(IntPtr data);
        [DllImport(CoreFoundation)] private static extern void CFRelease(IntPtr value);
    }
}
