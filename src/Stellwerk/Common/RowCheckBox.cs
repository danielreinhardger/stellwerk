using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Stellwerk.Common;

/// <summary>
/// A check box for lists. The one of WinUI draws its mark as a small film. That takes 0.45 MB for each box, also for those without a mark,
/// and on Apps it was more than everything else on the page. This one has the same look, but its mark is a plain symbol.
/// </summary>
public sealed partial class RowCheckBox : CheckBox
{
    /// <summary>What the mark is called in the template of WinUI.</summary>
    const string Mark = "CheckGlyph";

    /// <summary>An AnimatedIcon. Not cast to that, because a mistake while the page is laid out ends the program without a word.</summary>
    DependencyObject? _mark;

    /// <summary>
    /// WinUI only gives its look to its own controls. One that is made from them has to name it, or it looks as in Windows 10, where the
    /// mark is something else.
    /// </summary>
    public RowCheckBox()
    {
        Style = (Style)Application.Current.Resources["DefaultCheckBoxStyle"];
        Checked += (_, _) => ShowMark();
        Unchecked += (_, _) => ShowMark();
    }

    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _mark = GetTemplateChild(Mark);
        _mark?.SetValue(AnimatedIcon.SourceProperty, null);     // it then takes the symbol that WinUI has for older versions of Windows
        ShowMark();
    }

    /// <summary>
    /// The film hides itself, the symbol does not. Not with Visibility: an icon that is hidden from the start stays empty when it is shown.
    /// </summary>
    void ShowMark() => _mark?.SetValue(OpacityProperty, IsChecked == true ? 1.0 : 0.0);
}
