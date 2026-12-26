using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;

namespace Stellwerk.Common;

/// <summary>
/// A card as in Windows Settings: symbol or picture, title and text on the left, its content on the right, and details that fold open
/// below. Everything on the pages is one of these. WinUI has its Expander for this, but one of them takes about 0.3 MB, and lists are long.
/// </summary>
[ContentProperty(Name = nameof(Extra))]
public sealed partial class Card : UserControl
{
    public static readonly DependencyProperty GlyphProperty = Register<string>(nameof(Glyph), "");
    public static readonly DependencyProperty ToneProperty = Register<Tone>(nameof(Tone), Tone.None);
    public static readonly DependencyProperty IconProperty = Register<object>(nameof(Icon), null);
    public static readonly DependencyProperty TitleProperty = Register<string>(nameof(Title), "");
    public static readonly DependencyProperty DetailProperty = Register<string>(nameof(Detail), "");
    public static readonly DependencyProperty NoteProperty = Register<string>(nameof(Note), "");
    public static readonly DependencyProperty NoteToneProperty = Register<Tone>(nameof(NoteTone), Tone.Warn);
    public static readonly DependencyProperty IsMarkedProperty = Register<bool>(nameof(IsMarked), false);
    public static readonly DependencyProperty LeadingProperty = Register<object>(nameof(Leading), null);
    public static readonly DependencyProperty ExtraProperty = Register<object>(nameof(Extra), null);
    public static readonly DependencyProperty TipProperty = Register<object>(nameof(Tip), null);
    public static readonly DependencyProperty DetailsProperty = Register<object>(nameof(Details), null);

    public Card() => InitializeComponent();

    /// <summary>Shown as long as there is no picture.</summary>
    public string Glyph { get => (string)GetValue(GlyphProperty); set => SetValue(GlyphProperty, value); }
    /// <summary>The colour of the symbol.</summary>
    public Tone Tone { get => (Tone)GetValue(ToneProperty); set => SetValue(ToneProperty, value); }
    public Picture? Icon { get => (Picture?)GetValue(IconProperty); set => SetValue(IconProperty, value); }
    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string Detail { get => (string)GetValue(DetailProperty); set => SetValue(DetailProperty, value); }
    /// <summary>A second line for what went wrong.</summary>
    public string Note { get => (string)GetValue(NoteProperty); set => SetValue(NoteProperty, value); }
    public Tone NoteTone { get => (Tone)GetValue(NoteToneProperty); set => SetValue(NoteToneProperty, value); }
    /// <summary>Draws the frame in the accent colour.</summary>
    public bool IsMarked { get => (bool)GetValue(IsMarkedProperty); set => SetValue(IsMarkedProperty, value); }
    /// <summary>What stands before the picture, such as a check box.</summary>
    public object? Leading { get => GetValue(LeadingProperty); set => SetValue(LeadingProperty, value); }
    /// <summary>What stands on the right.</summary>
    public object? Extra { get => GetValue(ExtraProperty); set => SetValue(ExtraProperty, value); }
    /// <summary>The tooltip. Open details never have it.</summary>
    public object? Tip { get => GetValue(TipProperty); set => SetValue(TipProperty, value); }
    public DetailsPane? Details { get => (DetailsPane?)GetValue(DetailsProperty); set => SetValue(DetailsProperty, value); }

    /// <summary>The card was clicked, and nothing on it. The card then also shows that it can be clicked.</summary>
    public event EventHandler? Pressed;

    static DependencyProperty Register<T>(string name, object? initial) =>
        DependencyProperty.Register(name, typeof(T), typeof(Card), new(initial));

    internal static Style SurfaceStyle(bool isMarked) => (Style)Application.Current.Resources[isMarked ? "MarkedSurface" : "CardSurface"];
    /// <summary>So that the details begin where the title does. What stands before the picture is a check box, 42 wide.</summary>
    internal static Thickness BelowTitle(object? leading) => new(leading is null ? 48 : 90, 12, 0, 14);
    internal static bool HasDetails(DetailsPane? details) => details is not null;
    internal static Style StyleOfFact(Tone tone) =>
        tone == Tone.None ? (Style)Application.Current.Resources["CaptionTextBlockStyle"] : Show.TextStyle(tone);
    internal static string NameOfDetails(string title) => $"Details of {title}";

    void OnTapped(object sender, TappedRoutedEventArgs e)
    {
        if (!IsOnControl(e.OriginalSource as DependencyObject)) Pressed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Buttons on the card do something else than the card.</summary>
    bool IsOnControl(DependencyObject? element)
    {
        for (; element is not null && element != Head; element = VisualTreeHelper.GetParent(element))
            if (element is ButtonBase or ToggleSwitch or ComboBox) return true;
        return false;
    }

    void OnPointerEntered(object sender, PointerRoutedEventArgs e)
    {
        if (Pressed is not null) Head.Background = (Brush)Application.Current.Resources["SubtleFillColorSecondaryBrush"];
    }

    void OnPointerExited(object sender, PointerRoutedEventArgs e) => Head.Background = Transparent;
    static readonly SolidColorBrush Transparent = new(Microsoft.UI.Colors.Transparent);
}
