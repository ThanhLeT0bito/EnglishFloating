using Avalonia;

namespace PteFloatingSentence.Mac.Tests;

[TestClass]
public sealed class MacWindowPositionTests
{
    [TestMethod]
    public void OffscreenSavedPositionIsClampedIntoWorkingArea()
    {
        var area = new PixelRect(100, 50, 1200, 800);
        Assert.AreEqual(new PixelPoint(100, 50),
            MacWindowPosition.Clamp(new PixelPoint(-900, -400), area, 760, 90));
        Assert.AreEqual(new PixelPoint(540, 760),
            MacWindowPosition.Clamp(new PixelPoint(4000, 4000), area, 760, 90));
    }
}
