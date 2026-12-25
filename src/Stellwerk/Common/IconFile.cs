using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Stellwerk.Common;

/// <summary>Reads an icon out of a program or icon file.</summary>
static class IconFile
{
    const int Size = 48;
    const uint FileNotFound = uint.MaxValue;

    /// <param name="location">A file, optionally with quotes, variables such as %SystemRoot%, and ",index".</param>
    public static ImageSource? Read(string location)
    {
        var (file, index) = Split(Environment.ExpandEnvironmentVariables(location.Trim().Trim('"')));
        return File.Exists(file) ? Extract(file, index) : null;
    }

    static (string File, int Index) Split(string location)
    {
        var comma = location.LastIndexOf(',');
        return comma > 0 && int.TryParse(location[(comma + 1)..], out var index)
            ? (location[..comma].Trim('"'), index)
            : (location, 0);
    }

    static BitmapSource? Extract(string file, int index)
    {
        var icons = new nint[1];
        var found = PrivateExtractIconsW(file, index, Size, Size, icons, null, 1, 0);
        if (found is 0 or FileNotFound || icons[0] == 0) return null;
        try
        {
            var picture = Imaging.CreateBitmapSourceFromHIcon(icons[0], Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            picture.Freeze();
            return picture;
        }
        finally { DestroyIcon(icons[0]); }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern uint PrivateExtractIconsW(
        string file, int index, int width, int height, [Out] nint[] icons, int[]? ids, uint count, uint flags);

    [DllImport("user32.dll")]
    static extern bool DestroyIcon(nint icon);
}
