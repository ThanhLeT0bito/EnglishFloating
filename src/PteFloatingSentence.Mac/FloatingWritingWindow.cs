using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Mac;

public sealed class FloatingWritingWindow : Window
{
    private readonly WritingPracticeView _view;
    private readonly Action<bool> _visibility;

    public FloatingWritingWindow(MacAppController controller, IWritingCoach coach, WritingHistoryBook history,
        ISentenceAudioPlayback? audio, Action<bool> visibility, Action<PteFloatingSentence.Core.GrammarTopic>? openLesson = null,
        Action? startPractice = null, Action? openSettings = null, Action? quit = null)
    {
        _visibility = visibility;
        Width = 680;
        MinWidth = 540;
        MaxHeight = 650;
        SizeToContent = SizeToContent.Height;
        Title = "EnglishFloating · Writing";
        WindowDecorations = WindowDecorations.None;
        ShowInTaskbar = false;
        Topmost = true;
        Background = Brushes.Transparent;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        MacWindowSpaces.Attach(this);
        _view = new WritingPracticeView(controller, coach, history, audio, floating: true);
        _view.ExitRequested += Stop;
        if (openLesson != null) _view.OpenLesson += topic => { Stop(); openLesson(topic); };
        var frame = new Border
        {
            Child = _view, Padding = new Thickness(18, 12), CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(2), Background = Brush.Parse("#FA121722"),
            BorderBrush = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.Parse("#3B82F6"), 0), new GradientStop(Color.Parse("#5EEAD4"), 1) }
            }
        };
        frame.ContextMenu = OverlayMenu.Create(("Start Practice", startPractice), ("Exit Writing", Stop),
            ("Settings", openSettings), ("Exit", quit));
        Content = frame;
        // Expanded options and long results can resize the native backing surface after layout.
        SizeChanged += (_, _) => RequestAnimationFrame(_ =>
        {
            if (IsVisible) frame.InvalidateVisual();
        });
        frame.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) BeginMoveDrag(e);
        };
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            e.Handled = true;
            Stop();
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        Closing += (_, e) =>
        {
            if (e.CloseReason != WindowCloseReason.WindowClosing) return;
            e.Cancel = true;
            Stop();
        };
        Closed += (_, _) => _view.Dispose();
    }

    public async Task StartAsync(PixelPoint position)
    {
        if (!IsVisible)
        {
            var screen = Screens.ScreenFromPoint(position) ?? Screens.Primary;
            if (screen != null)
            {
                MaxHeight = Math.Min(650, screen.WorkingArea.Height / screen.Scaling);
                position = MacWindowPosition.Clamp(position, screen.WorkingArea,
                    (int)Math.Ceiling(Width * screen.Scaling), (int)Math.Ceiling(MaxHeight * screen.Scaling));
            }
            Position = position;
            _visibility(true);
            Show();
        }
        Activate();
        await _view.ActivateAsync();
    }

    public void Stop()
    {
        if (!IsVisible) return;
        _view.Deactivate();
        Hide();
        _visibility(false);
    }

    public void DisposeContent() => _view.Dispose();
}
