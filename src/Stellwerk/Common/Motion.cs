using System.Windows;
using System.Windows.Media.Animation;

namespace Stellwerk.Common;

/// <summary>Short animations, unless the user has switched them off in Windows.</summary>
public static class Motion
{
    public static bool IsOn => SystemParameters.ClientAreaAnimation;

    /// <summary>Moves a property from one value to another and slows down at the end.</summary>
    public static void Play(IAnimatable target, DependencyProperty property, double from, double to, int milliseconds)
    {
        if (!IsOn) return;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        target.BeginAnimation(property, new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(milliseconds)) { EasingFunction = ease });
    }
}
