using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.ApplicationModel;
using Windows.Management.Deployment;

namespace Stellwerk.Common;

/// <summary>Reads the logo of an app from the Store.</summary>
static class StoreLogo
{
    const int BytesPerPixel = 4, Opacity = 3;
    /// <summary>Anything fainter counts as empty.</summary>
    const byte FaintestOpacity = 16;

    public static ImageSource? Read(string family)
    {
        var package = new PackageManager().FindPackagesForUser("", family).FirstOrDefault(p => !p.IsResourcePackage);
        return package is null ? null : CutEmptyBorder(Load(package));
    }

    static BitmapFrame Load(Package package)
    {
        var size = new Windows.Foundation.Size(64, 64);
        var logo = package.GetAppListEntries().FirstOrDefault()?.DisplayInfo.GetLogo(size)
            ?? package.GetLogoAsRandomAccessStreamReference(size);
        using var source = logo.OpenReadAsync().AsTask().GetAwaiter().GetResult().AsStreamForRead();
        var copy = new MemoryStream();
        source.CopyTo(copy);
        copy.Position = 0;
        return BitmapFrame.Create(copy, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
    }

    /// <summary>Store logos often sit small in a large empty tile. Without the empty border all icons have the same size.</summary>
    static BitmapSource CutEmptyBorder(BitmapSource logo)
    {
        var picture = new FormatConvertedBitmap(logo, PixelFormats.Pbgra32, null, 0);
        var square = SquareAround(FilledPart(picture), picture.PixelWidth, picture.PixelHeight);
        BitmapSource result = square.IsEmpty ? picture : new CroppedBitmap(picture, square);
        result.Freeze();
        return result;
    }

    /// <summary>The smallest area with everything that can be seen, or an empty one.</summary>
    static Int32Rect FilledPart(BitmapSource picture)
    {
        var (width, height) = (picture.PixelWidth, picture.PixelHeight);
        var stride = width * BytesPerPixel;
        var pixels = new byte[stride * height];
        picture.CopyPixels(pixels, stride, 0);

        int left = width, top = height, right = -1, bottom = -1;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (pixels[y * stride + x * BytesPerPixel + Opacity] <= FaintestOpacity) continue;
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
