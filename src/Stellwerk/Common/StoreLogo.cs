using Stellwerk.Core.Apps;
using Windows.Graphics;
using Windows.Graphics.Imaging;

namespace Stellwerk.Common;

/// <summary>Reads the logo of an app from the Store.</summary>
static class StoreLogo
{
    const int Size = 64;
    /// <summary>Windows hands over what the app brought along. Nobody needs more than this for a logo.</summary>
    internal const int LargestSide = 2048;
    /// <summary>Anything fainter counts as empty.</summary>
    const byte FaintestOpacity = 16;

    /// <summary>Waits for the disk, so call it in the background.</summary>
    public static Picture? Read(string family) =>
        StoreApps.Logo(family, Size) is { } file ? ReadAsync(file).GetAwaiter().GetResult() : null;

    /// <summary>Never larger than it is shown. Whole logos took 440 KB each.</summary>
    internal static async Task<Picture?> ReadAsync(byte[] file)
    {
        using var stream = new MemoryStream(file).AsRandomAccessStream();
        var decoder = await BitmapDecoder.CreateAsync(stream).AsTask().ConfigureAwait(false);
        var (width, height) = ((int)decoder.PixelWidth, (int)decoder.PixelHeight);
        if (width > LargestSide || height > LargestSide) return null;

        var whole = new Picture(width, height, await PixelsAsync(new BitmapTransform()).ConfigureAwait(false));
        // Store logos often sit small in a large empty tile. Without the empty border all icons have the same size.
        var part = SquareAround(FilledPart(whole), width, height);
        var scale = Math.Min(1, (double)Size / Math.Max(part.Width, part.Height));
        if (scale == 1 && part.Width == width && part.Height == height) return whole;

        // Windows scales first and cuts afterwards, so what to cut is in the scaled picture.
        var (smallWidth, smallHeight) = (Scaled(width), Scaled(height));
        var cut = new BitmapBounds
        {
            Width = Math.Min(Scaled(part.Width), smallWidth),
            Height = Math.Min(Scaled(part.Height), smallHeight),
        };
        cut.X = Math.Min((uint)(part.X * scale), smallWidth - cut.Width);
        cut.Y = Math.Min((uint)(part.Y * scale), smallHeight - cut.Height);
        return new((int)cut.Width, (int)cut.Height, await PixelsAsync(new()
        {
            ScaledWidth = smallWidth,
            ScaledHeight = smallHeight,
            InterpolationMode = BitmapInterpolationMode.Fant,
            Bounds = cut,
        }).ConfigureAwait(false));

        uint Scaled(int length) => (uint)Math.Max(1, Math.Round(length * scale));

        async Task<byte[]> PixelsAsync(BitmapTransform transform) =>
            (await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, transform,
                ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage).AsTask().ConfigureAwait(false))
            .DetachPixelData();
    }

    /// <summary>The smallest area with everything that can be seen, or all of it when there is nothing to see.</summary>
    static RectInt32 FilledPart(Picture picture)
    {
        int left = picture.Width, top = picture.Height, right = -1, bottom = -1;
        for (var y = 0; y < picture.Height; y++)
        {
            for (var x = 0; x < picture.Width; x++)
            {
                if (picture.Pixels[(y * picture.Width + x) * Picture.BytesPerPixel + Picture.Opacity] <= FaintestOpacity) continue;
                (left, right) = (Math.Min(left, x), Math.Max(right, x));
                (top, bottom) = (Math.Min(top, y), Math.Max(bottom, y));
            }
        }
        return right < 0 ? new(0, 0, picture.Width, picture.Height) : new(left, top, right - left + 1, bottom - top + 1);
    }

    /// <summary>A square with the area in its middle, as far as the picture allows.</summary>
    static RectInt32 SquareAround(RectInt32 area, int width, int height)
    {
        var side = Math.Min(Math.Max(area.Width, area.Height), Math.Min(width, height));
        var x = Math.Clamp((2 * area.X + area.Width - side) / 2, 0, width - side);
        var y = Math.Clamp((2 * area.Y + area.Height - side) / 2, 0, height - side);
        return new(x, y, side, side);
    }
}
