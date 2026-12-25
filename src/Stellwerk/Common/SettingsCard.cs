using System.Windows;
using System.Windows.Controls;

namespace Stellwerk.Common;

/// <summary>A card as in Windows Settings: symbol, title and a line of text on the left, its content on the right.</summary>
public sealed class SettingsCard : ContentControl
{
    public static readonly DependencyProperty GlyphProperty = Register(nameof(Glyph));
    public static readonly DependencyProperty TitleProperty = Register(nameof(Title));
    public static readonly DependencyProperty DetailProperty = Register(nameof(Detail));

    public string Glyph { get => (string)GetValue(GlyphProperty); set => SetValue(GlyphProperty, value); }
    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string Detail { get => (string)GetValue(DetailProperty); set => SetValue(DetailProperty, value); }

    static DependencyProperty Register(string name) => DependencyProperty.Register(name, typeof(string), typeof(SettingsCard), new(""));
}
