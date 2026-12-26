using System.Runtime.InteropServices;

namespace Stellwerk.Common;

/// <summary>Reads the pixels of a drawing of Windows, in the order in which <see cref="Picture"/> has them.</summary>
static unsafe partial class Bitmap
{
    public static byte[] PixelsOf(nint bitmap, int width, int height)
    {
        const int fromTheTop = -1;
        var pixels = new byte[width * height * Picture.BytesPerPixel];
        var format = new Header
        {
            Length = sizeof(Header),
            Width = width,
            Height = height * fromTheTop,
            Planes = 1,
            BitsPerPixel = 8 * Picture.BytesPerPixel,
        };
        var screen = GetDC(0);
        try
        {
            fixed (byte* start = pixels) GetDIBits(screen, bitmap, 0, (uint)height, start, ref format, 0);
        }
        finally { ReleaseDC(0, screen); }
        return pixels;
    }

    struct Header
    {
        public int Length, Width, Height;
        public short Planes, BitsPerPixel;
        public int Compression, Bytes, PerMetreX, PerMetreY, Colours, ImportantColours;
    }

    [LibraryImport("user32.dll")] private static partial nint GetDC(nint window);
    [LibraryImport("user32.dll")] private static partial int ReleaseDC(nint window, nint screen);
    [LibraryImport("gdi32.dll")]
    private static partial int GetDIBits(nint screen, nint bitmap, uint first, uint lines, byte* pixels, ref Header format, uint use);
}
