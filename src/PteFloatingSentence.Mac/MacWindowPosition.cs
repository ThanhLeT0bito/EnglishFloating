using Avalonia;

namespace PteFloatingSentence.Mac;

public static class MacWindowPosition
{
    public static PixelPoint Clamp(PixelPoint requested, PixelRect workingArea, int windowWidth, int windowHeight)
    {
        var maxX = Math.Max(workingArea.X, workingArea.X + workingArea.Width - Math.Max(1, windowWidth));
        var maxY = Math.Max(workingArea.Y, workingArea.Y + workingArea.Height - Math.Max(1, windowHeight));
        return new PixelPoint(
            Math.Clamp(requested.X, workingArea.X, maxX),
            Math.Clamp(requested.Y, workingArea.Y, maxY));
    }
}
