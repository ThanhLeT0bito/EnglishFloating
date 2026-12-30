using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Point = System.Windows.Point;
using ScrollBar = System.Windows.Controls.Primitives.ScrollBar;
using Size = System.Windows.Size;

namespace PteFloatingSentence.Windows;

/// <summary>Keeps a long sentence on the screen: the text scrolls and the card moves into view. What fits is left alone.</summary>
public partial class FloatingWindow
{
    private const double MaxTextWidth = 900;
    private const double MinNavigationButtonSize = 48;

    // Practice shows a header above the words, and the feedback and "completed" rows below them.
    private const double PracticeRowsHeight = 130;

    /// <summary>Where the learner put the window, while a long sentence is shown somewhere else; otherwise null.</summary>
    private Point? _home;
    private bool _isDragging;

    /// <summary>Replaces the real screen in tests.</summary>
    internal Func<Rect>? WorkAreaProvider { get; init; }

    /// <summary>The part of the window's monitor that the taskbar leaves free, in WPF units.</summary>
    private Rect WorkArea()
    {
        if (WorkAreaProvider is not null)
            return WorkAreaProvider();

        var dpi = VisualTreeHelper.GetDpi(this);
        var handle = new WindowInteropHelper(this).Handle;
        var screen = handle != IntPtr.Zero ? System.Windows.Forms.Screen.FromHandle(handle)
            : double.IsNaN(Left) || double.IsNaN(Top) ? System.Windows.Forms.Screen.PrimaryScreen
            : System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)(Left * dpi.DpiScaleX), (int)(Top * dpi.DpiScaleY)));
        if (screen is null)
            return SystemParameters.WorkArea;

        var area = screen.WorkingArea;
        return new Rect(area.Left / dpi.DpiScaleX, area.Top / dpi.DpiScaleY, area.Width / dpi.DpiScaleX, area.Height / dpi.DpiScaleY);
    }

    /// <summary>Width of the two buttons at <paramref name="size"/> with their margins.</summary>
    private double NavigationWidth(double size) =>
        _hasMultipleSentences
            ? 2 * size + PreviousButton.Margin.Left + PreviousButton.Margin.Right + NextButton.Margin.Left + NextButton.Margin.Right
            : 0;

    private void LimitTextSize()
    {
        var area = WorkArea();
        var frame = CardFrame();
        var width = Math.Clamp(area.Width - frame.Width - NavigationWidth(MinNavigationButtonSize), 200, MaxTextWidth);
        SentenceBox.MaxWidth = PracticeContainer.MaxWidth = VocabularyPanel.MaxWidth = width;

        SentenceFooter.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        SentenceBox.MaxHeight = Math.Max(80, area.Height - frame.Height - SentenceFooter.DesiredSize.Height);
        PracticeScroll.MaxHeight = Math.Max(80, area.Height - frame.Height - PracticeRowsHeight);
    }

    /// <summary>What the card adds around its content.</summary>
    private Size CardFrame() => new(
        SentenceCard.Padding.Left + SentenceCard.Padding.Right + SentenceBackground.Padding.Left + SentenceBackground.Padding.Right,
        SentenceCard.Padding.Top + SentenceCard.Padding.Bottom + SentenceBackground.Padding.Top + SentenceBackground.Padding.Bottom);

    private void ApplyNavigationButtonSize(Size card)
    {
        // As tall as the card, but the window must still fit across the screen.
        var room = (WorkArea().Width - card.Width - NavigationWidth(0)) / 2;
        var limit = Math.Max(MinNavigationButtonSize, Math.Floor(room));
        var size = Math.Round(card.Height);
        // Past 250 the buttons keep the size they had.
        if (size is < 24 or > 250)
            size = PreviousButton.Width;
        if (double.IsNaN(size))
            size = MinNavigationButtonSize;

        size = Math.Min(size, limit);
        PreviousButton.Width = PreviousButton.Height = NextButton.Width = NextButton.Height = size;
        PreviousButton.FontSize = NextButton.FontSize = Math.Max(14, Math.Round(size * 0.38));
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        MoveCardIntoView();
    }

    /// <summary>
    /// Moves the window just enough to show the whole card, and back to the learner's place when the card fits there
    /// again. The temporary place is not saved.
    /// </summary>
    private void MoveCardIntoView()
    {
        if (_isDragging || !IsVisible || double.IsNaN(Left) || double.IsNaN(Top))
            return;

        var home = _home ?? new Point(Left, Top);
        var target = home;
        if (!IsWritingMode)
        {
            var area = WorkArea();
            var corner = SentenceCard.TransformToAncestor(this).Transform(new Point());
            target = new Point(
                FitInto(home.X + corner.X, SentenceCard.ActualWidth, area.Left, area.Right) - corner.X,
                FitInto(home.Y + corner.Y, SentenceCard.ActualHeight, area.Top, area.Bottom) - corner.Y);
        }

        _home = target == home ? null : home;
        if (target.X != Left)
            Left = target.X;
        if (target.Y != Top)
            Top = target.Y;
    }

    private static double FitInto(double start, double length, double min, double max) => Math.Max(min, Math.Min(start, max - length));

    /// <summary>Called after a drag that began at <paramref name="before"/>.</summary>
    internal void OnDropped(Point before)
    {
        if (before != new Point(Left, Top))
            _home = null;
        var place = _home ?? new Point(Left, Top);
        PositionChanged?.Invoke(this, (place.X, place.Y));
        LimitTextSize(); // it may be on another monitor now
    }

    /// <summary>The sentence takes no mouse input while its words cannot be clicked, so the card scrolls it.</summary>
    private void SentenceCard_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (!SentenceBox.IsVisible || SentenceBox.IsHitTestVisible)
            return;
        SentenceBox.ScrollToVerticalOffset(SentenceBox.VerticalOffset - e.Delta / 2.0);
        e.Handled = true;
    }

    private static bool IsWithinScrollBar(object originalSource)
    {
        for (var current = originalSource as DependencyObject; current is not null; current = GetAnyParent(current))
        {
            if (current is ScrollBar)
                return true;
        }

        return false;
    }

    /// <summary>Drops the selection where it is: moving it to the start would scroll a long sentence back up.</summary>
    private void ClearSentenceSelection()
    {
        var end = SentenceBox.Selection.End;
        SentenceBox.Selection.Select(end, end);
    }
}
