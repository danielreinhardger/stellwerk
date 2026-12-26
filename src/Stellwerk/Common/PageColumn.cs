using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace Stellwerk.Common;

/// <summary>
/// The column of a page: one thing below the other, as wide as the window allows but not wider than in Windows Settings, and in the middle.
/// A StackPanel with a MaxWidth ends up too far to the right in a wide window, each page a little differently.
/// </summary>
public sealed partial class PageColumn : Panel
{
    const double Widest = 1000, Side = 36, Top = 24, Bottom = 36;

    internal static double WidthIn(double room) => Math.Clamp(room - 2 * Side, 0, Widest);

    protected override Size MeasureOverride(Size availableSize)
    {
        var (width, height) = (WidthIn(availableSize.Width), Top + Bottom);
        foreach (var child in Children)
        {
            child.Measure(new(width, double.PositiveInfinity));
            height += child.DesiredSize.Height;
        }
        return new(width + 2 * Side, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var (width, y) = (WidthIn(finalSize.Width), Top);
        foreach (var child in Children)
        {
            child.Arrange(new((finalSize.Width - width) / 2, y, width, child.DesiredSize.Height));
            y += child.DesiredSize.Height;
        }
        return finalSize;
    }
}
