using System.Windows;
using System.Windows.Controls;

namespace PteFloatingSentence.Windows;

/// <summary>Place history below the workspace when two columns would squeeze the controls.</summary>
public sealed class MeetingLayout : Grid
{
    public MeetingLayout()
    {
        ColumnDefinitions.Add(new ColumnDefinition());
        ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        SizeChanged += (_, e) =>
        {
            if (Children.Count != 2 || Children[1] is not FrameworkElement history) return;
            bool stacked = e.NewSize.Width < 850;
            SetColumn(history, stacked ? 0 : 1);
            SetRow(history, stacked ? 1 : 0);
            history.Width = stacked ? double.NaN : 284;
            history.Margin = stacked ? new Thickness(0, 14, 0, 0) : new Thickness(16, 0, 0, 0);
        };
    }
}
