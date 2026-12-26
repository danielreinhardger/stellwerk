using Microsoft.UI.Xaml;

namespace Stellwerk.Common;

static class ViewExtensions
{
    /// <summary>The entry that a button in a list belongs to. The template puts it into the Tag.</summary>
    public static T Entry<T>(this object sender) => (T)((FrameworkElement)sender).Tag;
}
