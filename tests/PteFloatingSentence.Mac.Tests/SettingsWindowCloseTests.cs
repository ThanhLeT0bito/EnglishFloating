using Avalonia.Controls;

namespace PteFloatingSentence.Mac.Tests;

[TestClass]
public sealed class SettingsWindowCloseTests
{
    [TestMethod]
    public void UserCloseHidesSettings()
    {
        Assert.IsTrue(SettingsWindow.ShouldHideInsteadOfClose(false, WindowCloseReason.WindowClosing));
        Assert.IsTrue(SettingsWindow.ShouldHideInsteadOfClose(false, WindowCloseReason.Undefined));
    }

    [TestMethod]
    public void QuitLogoutAndRestartAreNeverBlocked()
    {
        Assert.IsFalse(SettingsWindow.ShouldHideInsteadOfClose(false, WindowCloseReason.ApplicationShutdown));
        Assert.IsFalse(SettingsWindow.ShouldHideInsteadOfClose(false, WindowCloseReason.OSShutdown));
    }

    [TestMethod]
    public void ExplicitQuitButtonClosesSettings() =>
        Assert.IsFalse(SettingsWindow.ShouldHideInsteadOfClose(true, WindowCloseReason.WindowClosing));

    [TestMethod]
    public void OverlaysJoinAllSpacesAndFullScreenApps() =>
        Assert.AreEqual((nuint)0x101, MacWindowSpaces.OverlayCollectionBehavior);
}
