using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Stellwerk.Common;

namespace Stellwerk.Tests.Common;

public class StoreLogoTests
{
    const int BytesPerPixel = 4;

    /// <summary>An empty picture with a filled rectangle, as a file.</summary>
    static byte[] Picture(int width, int height, int left, int top, int filledWidth, int filledHeight)
    {
        var pixels = new byte[width * height * BytesPerPixel];
        for (var y = top; y < top + filledHeight; y++)
            Array.Fill(pixels, (byte)255, (y * width + left) * BytesPerPixel, filledWidth * BytesPerPixel);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(
            BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * BytesPerPixel)));
        using var file = new MemoryStream();
        encoder.Save(file);
        return file.ToArray();
    }

    /// <summary>A large logo would stay in memory for as long as the window is open.</summary>
    [Fact]
    public void Large_logos_are_kept_in_the_size_they_are_shown_in()
    {
        var logo = StoreLogo.Read(Picture(300, 300, 100, 120, 128, 64))!;
        Assert.Equal((64, 64), (logo.PixelWidth, logo.PixelHeight));
        Assert.True(logo.IsFrozen);
        Assert.False(logo is CroppedBitmap or TransformedBitmap or FormatConvertedBitmap);     // each of them keeps the large one
    }

    [Fact]
    public void Small_logos_lose_only_their_empty_border()
    {
        var logo = StoreLogo.Read(Picture(48, 48, 14, 10, 20, 20))!;
        Assert.Equal((20, 20), (logo.PixelWidth, logo.PixelHeight));
        var pixels = new byte[20 * 20 * BytesPerPixel];
        logo.CopyPixels(pixels, 20 * BytesPerPixel, 0);
        Assert.All(pixels, value => Assert.Equal(255, value));
    }

    [Fact]
    public void A_logo_without_anything_in_it_stays_as_it_is() => Assert.Equal(48, StoreLogo.Read(Picture(48, 48, 0, 0, 0, 0))!.PixelWidth);

    [Fact]
    public void An_absurdly_large_one_is_not_even_opened() =>
        Assert.Null(StoreLogo.Read(Picture(StoreLogo.LargestSide + 1, 1, 0, 0, 1, 1)));
}
