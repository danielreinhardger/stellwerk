using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Stellwerk.Common;
using Stellwerk.Home;
using Stellwerk.Shell;
using WinRT;

// The native program only brings along what it can see being used. Lists that go to the window as they are have to be named.
[assembly: GeneratedWinRTExposedExternalType(typeof(List<object>))]
[assembly: GeneratedWinRTExposedExternalType(typeof(ObservableCollection<Hint>))]
[assembly: GeneratedWinRTExposedExternalType(typeof(ObservableCollection<LogLine>))]
[assembly: GeneratedWinRTExposedExternalType(typeof(ObservableCollection<RunningRow>))]
[assembly: GeneratedWinRTExposedExternalType(typeof(ObservableCollection<StartChoice>))]

namespace Stellwerk.Common;

/// <summary>What the pages call in their bindings to turn a value into something that can be seen.</summary>
public static partial class Show
{
    /// <summary>The drawn form of a picture is large, so each is only made once, and goes when nothing shows the picture.</summary>
    static readonly ConditionalWeakTable<Picture, ImageSource> Drawn = [];

    public static Visibility Text(string text) => When(text != "");
    public static Visibility Any(int count) => When(count > 0);
    public static Visibility Thing(object? thing) => When(thing is not null);
    public static Visibility NoThing(object? thing) => When(thing is null);
    public static Visibility Unless(bool isTrue) => When(!isTrue);
    public static Visibility When(bool isTrue) => isTrue ? Visibility.Visible : Visibility.Collapsed;

    public static bool Not(bool isTrue) => !isTrue;
    public static string OnOff(bool isOn) => isOn ? "On" : "Off";

    /// <summary>For lists that are replaced as a whole. The window would not understand every kind of list that .NET has.</summary>
    public static object? List(IEnumerable<object>? items) => items is null ? null : new List<object>(items);

    public static Style TextStyle(Tone tone) => Look("Text", tone);
    public static Style SymbolStyle(Tone tone) => Look("Symbol", tone);
    public static Style PillStyle(Tone tone) => Look("Pill", tone);
    public static Style BadgeStyle(Tone tone) => Look("Badge", tone);

    /// <summary>A style instead of a brush, because styles follow when Windows changes between light and dark.</summary>
    static Style Look(string what, Tone tone) => (Style)Application.Current.Resources[what + tone];

    /// <summary>Only made when it is needed. A ring that stands still takes as much memory as one that turns.</summary>
    public static ProgressRing? Ring(bool isBusy) =>
        isBusy ? new() { Width = 20, Height = 20, MinWidth = 20, MinHeight = 20 } : null;

    public static InfoBarSeverity Severity(Tone tone) => tone switch
    {
        Tone.Good => InfoBarSeverity.Success,
        Tone.Warn => InfoBarSeverity.Warning,
        Tone.Bad => InfoBarSeverity.Error,
        _ => InfoBarSeverity.Informational,
    };

    public static ImageSource? Image(Picture? picture) => picture is null ? null : Drawn.GetValue(picture, Draw);

    static ImageSource Draw(Picture picture)
    {
        var bitmap = new WriteableBitmap(picture.Width, picture.Height);
        using (var pixels = bitmap.PixelBuffer.AsStream()) pixels.Write(picture.Pixels);
        return bitmap;
    }
}
