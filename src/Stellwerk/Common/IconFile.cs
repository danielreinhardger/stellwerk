using System.Runtime.InteropServices;

namespace Stellwerk.Common;

/// <summary>Reads an icon out of a program or icon file.</summary>
static unsafe partial class IconFile
{
    const int Size = 48;
    const uint FileNotFound = uint.MaxValue;

    /// <param name="location">A file, optionally with quotes, variables such as %SystemRoot%, and ",index".</param>
    public static Picture? Read(string location)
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

    static Picture? Extract(string file, int index)
    {
        nint icon = 0;
        var found = PrivateExtractIconsW(file, index, Size, Size, &icon, null, 1, 0);
        if (found is 0 or FileNotFound || icon == 0) return null;
        try
        {
            if (!GetIconInfo(icon, out var parts)) return null;
            try { return parts.Colours == 0 ? null : Draw(PixelsOf(parts.Colours), PixelsOf(parts.Mask)); }
            finally
            {
                DeleteObject(parts.Colours);
                DeleteObject(parts.Mask);
            }
        }
        finally { DestroyIcon(icon); }
    }

    /// <param name="mask">White where the background shows. Only old icons need it, because newer ones bring their own opacity.</param>
    static Picture Draw(byte[] colours, byte[] mask)
    {
        var bringsOpacity = Enumerable.Range(0, Size * Size).Any(n => colours[n * Picture.BytesPerPixel + Picture.Opacity] != 0);
        for (var at = 0; at < colours.Length; at += Picture.BytesPerPixel)
        {
            var opacity = bringsOpacity ? colours[at + Picture.Opacity] : mask[at] == 0 ? byte.MaxValue : 0;
            for (var colour = at; colour < at + Picture.Opacity; colour++)
                colours[colour] = (byte)(colours[colour] * opacity / byte.MaxValue);
            colours[at + Picture.Opacity] = (byte)opacity;
        }
        return new(Size, Size, colours);
    }

    static byte[] PixelsOf(nint bitmap) => Bitmap.PixelsOf(bitmap, Size, Size);

    struct IconParts
    {
        public int IsIcon, HotspotX, HotspotY;
        public nint Mask, Colours;
    }

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint PrivateExtractIconsW(
        string file, int index, int width, int height, nint* icons, int* ids, uint count, uint flags);
    [LibraryImport("user32.dll", EntryPoint = "GetIconInfo")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetIconInfo(nint icon, out IconParts parts);
    [LibraryImport("user32.dll")] private static partial int DestroyIcon(nint icon);
    [LibraryImport("gdi32.dll")] private static partial int DeleteObject(nint thing);
}
