using Avalonia.Controls;

namespace PteFloatingSentence.Mac;

internal static class OverlayMenu
{
    internal static ContextMenu Create(params (string Label, Action? Execute)[] commands)
    {
        var menu = new ContextMenu();
        foreach (var (label, execute) in commands)
        {
            if (execute == null) continue;
            var item = new MenuItem { Header = label };
            item.Click += (_, _) => execute();
            menu.Items.Add(item);
        }
        return menu;
    }
}
