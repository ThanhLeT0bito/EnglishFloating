using Avalonia.Controls;
using Avalonia.Media;

namespace PteFloatingSentence.Mac;

public sealed class LauncherWindow : Window
{
    public LauncherWindow(Action openSettings)
    {
        Title = "EnglishFloating launcher";
        Width = 52;
        Height = 52;
        CanResize = false;
        Topmost = true;
        ShowInTaskbar = false;
        WindowDecorations = Avalonia.Controls.WindowDecorations.None;
        MacWindowSpaces.Attach(this);
        var button = new Button
        {
            Content = "✦",
            FontSize = 24,
            Background = new SolidColorBrush(Color.Parse("#284B70")),
            Foreground = Brushes.White
        };
        button.Click += (_, _) => openSettings();
        Content = button;
    }
}
