using PteFloatingSentence.Mac.Infrastructure;

namespace PteFloatingSentence.Mac.Tests;

[TestClass]
public sealed class MacKeychainApiKeyStoreTests
{
    [TestMethod]
    public void SaveLoadClear_UsesKeychainAndTrimsKey()
    {
        var access = new MemoryKeychain();
        var store = new MacKeychainApiKeyStore(access);
        store.Save("  sample-key  ");
        Assert.AreEqual("sample-key", store.Load());
        store.Clear();
        Assert.IsNull(store.Load());
    }

    [TestMethod]
    public void SaveBlank_DeletesExistingKey()
    {
        var store = new MacKeychainApiKeyStore(new MemoryKeychain());
        store.Save("sample-key");
        store.Save("   ");
        Assert.IsNull(store.Load());
    }

    [TestMethod]
    public void KeychainFailure_IsReportedWithoutSecret()
    {
        var store = new MacKeychainApiKeyStore(new MemoryKeychain { WriteStatus = -25293 });
        var error = Assert.ThrowsException<InvalidOperationException>(() => store.Save("secret-value"));
        StringAssert.Contains(error.Message, "Keychain");
        Assert.IsFalse(error.Message.Contains("secret-value"));
    }

    private sealed class MemoryKeychain : IMacKeychainAccess
    {
        private byte[]? _value;
        public int WriteStatus { get; init; }
        public int Read(out byte[]? data) { data = _value?.ToArray(); return data is null ? -25300 : 0; }
        public int Write(byte[] data) { if (WriteStatus == 0) _value = data.ToArray(); return WriteStatus; }
        public int Delete() { _value = null; return 0; }
    }
}
