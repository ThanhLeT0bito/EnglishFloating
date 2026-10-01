namespace PteFloatingSentence.Mac.Tests;

[TestClass]
public sealed class MacSingleInstanceGuardTests
{
    [TestMethod]
    public void SecondInstanceCannotAcquireUntilFirstExits()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"EnglishFloating-lock-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "instance.lock");
        try
        {
            using (var first = MacSingleInstanceGuard.TryAcquire(path))
            {
                Assert.IsNotNull(first);
                using var second = MacSingleInstanceGuard.TryAcquire(path);
                Assert.IsNull(second);
            }
            using (var afterExit = MacSingleInstanceGuard.TryAcquire(path))
                Assert.IsNotNull(afterExit);
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }
}
