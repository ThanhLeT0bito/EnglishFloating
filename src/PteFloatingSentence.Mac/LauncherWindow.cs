using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace PteFloatingSentence.Mac;

public sealed class LauncherWindow : Window
{
    private Point? _pressPoint;
    private PointerPressedEventArgs? _pressArgs;
    private bool _dragged;

    public LauncherWindow(Action openSettings, Action? restoreOverlay = null)
    {
        Title = "EnglishFloating launcher";
        Width = 52;
        Height = 52;
        CanResize = false;
        Topmost = true;
        ShowInTaskbar = false;
        WindowDecorations = Avalonia.Controls.WindowDecorations.None;
        Background = Brushes.Transparent;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        MacWindowSpaces.Attach(this);

        var icon = new TextBlock
        {
            Text = "✦",
            FontSize = 22,
            Foreground = new SolidColorBrush(Color.Parse("#FFBAE6FD")),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        var pill = new Border
        {
            Width = 48,
            Height = 48,
            CornerRadius = new CornerRadius(24),
            Background = new SolidColorBrush(Color.Parse("#E6121722")),
            BorderThickness = new Thickness(2),
            BorderBrush = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(Color.Parse("#FF3B82F6"), 0),
                    new GradientStop(Color.Parse("#FF5EEAD4"), 1)
                }
            },
            Cursor = new Cursor(StandardCursorType.Hand),
            Child = icon
        };
        ToolTip.SetTip(pill, "Click to open Settings · Drag to move");

        pill.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
            _pressPoint = e.GetPosition(this);
            _pressArgs = e;
            _dragged = false;
        };
        pill.PointerMoved += (_, e) =>
        {
            if (_pressPoint is not { } start || _pressArgs is null || _dragged) return;
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) { _pressPoint = null; _pressArgs = null; return; }
            var current = e.GetPosition(this);
            if (Math.Abs(current.X - start.X) > 4 || Math.Abs(current.Y - start.Y) > 4)
            {
                _dragged = true;
                var args = _pressArgs;
                _pressPoint = null;
                _pressArgs = null;
                BeginMoveDrag(args);
            }
        };
        pill.PointerReleased += (_, _) =>
        {
            var wasClick = _pressPoint is not null && !_dragged;
            _pressPoint = null;
            _pressArgs = null;
            _dragged = false;
            if (wasClick) openSettings();
        };

        pill.ContextMenu = OverlayMenu.Create(("Settings", openSettings), ("Restore Overlay", restoreOverlay));
        Content = pill;
        Closing += (_, e) =>
        {
            if (e.CloseReason != WindowCloseReason.WindowClosing) return;
            e.Cancel = true;
            Hide();
        };
    }
}
