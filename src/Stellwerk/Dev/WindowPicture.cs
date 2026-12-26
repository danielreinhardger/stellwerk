using System.Runtime.InteropServices;
using Stellwerk.Common;

namespace Stellwerk.Dev;

/// <summary>Photographs a window with everything in it, also when another one is in front of it.</summary>
static partial class WindowPicture
{
    const uint WithoutFrame = 1, AsOnScreen = 2;

    public static Picture Take(nint window)
    {
        GetClientRect(window, out var area);
        var screen = GetDC(0);
        var canvas = CreateCompatibleDC(screen);
        var bitmap = CreateCompatibleBitmap(screen, area.Right, area.Bottom);
        try
        {
            var before = SelectObject(canvas, bitmap);
            PrintWindow(window, canvas, WithoutFrame | AsOnScreen);
            SelectObject(canvas, before);
            var pixels = Bitmap.PixelsOf(bitmap, area.Right, area.Bottom);
            for (var at = Picture.Opacity; at < pixels.Length; at += Picture.BytesPerPixel) pixels[at] = byte.MaxValue;
            return new(area.Right, area.Bottom, pixels);
        }
        finally
        {
            DeleteObject(bitmap);
            DeleteDC(canvas);
            ReleaseDC(0, screen);
        }
    }

    /// <summary>A tooltip or menu is a window of its own.</summary>
    public static nint? OpenPopup()
    {
        for (nint popup = 0; (popup = FindWindowExW(0, popup, "Microsoft.UI.Content.PopupWindowSiteBridge", null)) != 0;)
            if (GetWindowThreadProcessId(popup, 0) == GetCurrentThreadId() && IsWindowVisible(popup) != 0) return popup;
        return null;
    }

    struct Area
    {
        public int Left, Top, Right, Bottom;
    }

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindWindowExW(nint parent, nint after, string kind, string? title);
    [LibraryImport("user32.dll")] private static partial uint GetWindowThreadProcessId(nint window, nint process);
    [LibraryImport("user32.dll")] private static partial int IsWindowVisible(nint window);
    [LibraryImport("kernel32.dll")] private static partial uint GetCurrentThreadId();
    [LibraryImport("user32.dll")] private static partial int GetClientRect(nint window, out Area area);
    [LibraryImport("user32.dll")] private static partial int PrintWindow(nint window, nint canvas, uint how);
    [LibraryImport("user32.dll")] private static partial nint GetDC(nint window);
    [LibraryImport("user32.dll")] private static partial int ReleaseDC(nint window, nint screen);
    [LibraryImport("gdi32.dll")] private static partial nint CreateCompatibleDC(nint screen);
    [LibraryImport("gdi32.dll")] private static partial nint CreateCompatibleBitmap(nint screen, int width, int height);
    [LibraryImport("gdi32.dll")] private static partial nint SelectObject(nint canvas, nint thing);
    [LibraryImport("gdi32.dll")] private static partial int DeleteObject(nint thing);
    [LibraryImport("gdi32.dll")] private static partial int DeleteDC(nint canvas);
}
