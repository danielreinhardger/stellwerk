using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Stellwerk.Core.Apps;

namespace Stellwerk.Common;

/// <summary>Reads the logo of an app from the Store.</summary>
static class StoreLogo
{
    const int Size = 64, BytesPerPixel = 4, Opacity = 3;
    /// <summary>Windows hands over what the app brought along. Nobody needs more than this for a logo.</summary>
    internal const int LargestSide = 2048;
    /// <summary>Anything fainter counts as empty.</summary>
    const byte FaintestOpacity = 16;

    public static ImageSource? Read(string family) => StoreApps.Logo(family, Size) is { } file ? Read(file) : null;

    /// <summary>A small picture of its own. Pictures that are made from others keep all of them, which took 440 KB for each logo.</summary>
    internal static BitmapSource? Read(byte[] file)
    {
        var frame = BitmapDecoder.Create(new MemoryStream(file), BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
        if (frame.PixelWidth > LargestSide || frame.PixelHeight > LargestSide) return null;
        var picture = Copy(new FormatConvertedBitmap(frame, PixelFormats.Pbgra32, null, 0));
        // Store logos often sit small in a large empty tile. Without the empty border all icons have the same size.
        var square = SquareAround(FilledPart(picture), picture.PixelWidth, picture.PixelHeight);
        BitmapSource logo = square.IsEmpty ? picture : new CroppedBitmap(picture, square);
        var scale = (double)Size / Math.Max(logo.PixelWidth, logo.PixelHeight);
        return Copy(scale < 1 ? new TransformedBitmap(logo, new ScaleTransform(scale, scale)) : logo);
    }

    static BitmapSource Copy(BitmapSource picture)
    {
        var copy = BitmapSource.Create(picture.PixelWidth, picture.PixelHeight, picture.DpiX, picture.DpiY, PixelFormats.Pbgra32, null,
            PixelsOf(picture), picture.PixelWidth * BytesPerPixel);
        copy.Freeze();
        return copy;
    }

    static byte[] PixelsOf(BitmapSource picture)
    {
        var stride = picture.PixelWidth * BytesPerPixel;
        var pixels = new byte[stride * picture.PixelHeight];
        picture.CopyPixels(pixels, stride, 0);
        return pixels;
    }

    /// <summary>The smallest area with everything that can be seen, or an empty one.</summary>
    static Int32Rect FilledPart(BitmapSource picture)
    {
        var (width, height, pixels) = (picture.PixelWidth, picture.PixelHeight, PixelsOf(picture));
        int left = width, top = height, right = -1, bottom = -1;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (pixels[(y * width + x) * BytesPerPixel + Opacity] <= FaintestOpacity) continue;
                (left, right) = (Math.Min(left, x), Math.Max(right, x));
                (top, bottom) = (Math.Min(top, y), Math.Max(bottom, y));
            }
        }
        return right < 0 ? Int32Rect.Empty : new(left, top, right - left + 1, bottom - top + 1);
    }

    /// <summary>A square with the area in its middle, as far as the picture allows.</summary>
    static Int32Rect SquareAround(Int32Rect area, int width, int height)
    {
        if (area.IsEmpty) return area;
        var side = Math.Min(Math.Max(area.Width, area.Height), Math.Min(width, height));
        var x = Math.Clamp((2 * area.X + area.Width - side) / 2, 0, width - side);
        var y = Math.Clamp((2 * area.Y + area.Height - side) / 2, 0, height - side);
        return new(x, y, side, side);
    }
}
