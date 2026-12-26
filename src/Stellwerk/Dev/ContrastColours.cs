using Microsoft.UI.Xaml;

namespace Stellwerk.Dev;

/// <summary>Draws the window as with a contrast theme, without turning one on for the whole PC. For pictures only.</summary>
static class ContrastColours
{
    public const string Look = "HighContrast";

    public static void Use(ResourceDictionary resources)
    {
        foreach (var part in resources.MergedDictionaries) Use(part);
        if (!resources.ThemeDictionaries.TryGetValue(Look, out var contrast)) return;
        resources.ThemeDictionaries.Clear();
        resources.ThemeDictionaries["Default"] = contrast;      // Windows takes this one when there is none for the theme
    }
}
