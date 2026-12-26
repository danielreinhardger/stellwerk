using Stellwerk.Common;
using Windows.Graphics.Imaging;

namespace Stellwerk.Tests.Common;

public class StoreLogoTests
{
    /// <summary>An empty picture with a filled rectangle, as a file.</summary>
    static async Task<byte[]> FileAsync(int width, int height, int left, int top, int filledWidth, int filledHeight)
    {
        var pixels = new byte[width * height * Picture.BytesPerPixel];
        for (var y = top; y < top + filledHeight; y++)
            Array.Fill(pixels, (byte)255, (y * width + left) * Picture.BytesPerPixel, filledWidth * Picture.BytesPerPixel);
        using var file = new MemoryStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, file.AsRandomAccessStream());
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, (uint)width, (uint)height, 96, 96, pixels);
        await encoder.FlushAsync();
        return file.ToArray();
    }

    static async Task<Picture?> ReadAsync(int width, int height, int left, int top, int filledWidth, int filledHeight) =>
        await StoreLogo.ReadAsync(await FileAsync(width, height, left, top, filledWidth, filledHeight));

    /// <summary>A large logo would stay in memory for as long as the window is open.</summary>
    [Fact]
    public async Task Large_logos_are_kept_in_the_size_they_are_shown_in()
    {
        var logo = (await ReadAsync(300, 300, 100, 120, 128, 64))!;
        Assert.Equal((64, 64, 64 * 64 * Picture.BytesPerPixel), (logo.Width, logo.Height, logo.Pixels.Length));
        Assert.Equal(byte.MaxValue, OpacityAt(logo, 32, 32));       // the rectangle is in the middle, with empty space above and below
        Assert.Equal((0, 0), (OpacityAt(logo, 32, 4), OpacityAt(logo, 32, 60)));
    }

    static byte OpacityAt(Picture picture, int x, int y) =>
        picture.Pixels[(y * picture.Width + x) * Picture.BytesPerPixel + Picture.Opacity];

    [Fact]
    public async Task Small_logos_lose_only_their_empty_border()
    {
        var logo = (await ReadAsync(48, 48, 14, 10, 20, 20))!;
        Assert.Equal((20, 20), (logo.Width, logo.Height));
        Assert.All(logo.Pixels, value => Assert.Equal(byte.MaxValue, value));
    }

    [Theory]
    [InlineData(300, 100)]
    [InlineData(100, 300)]
    [InlineData(65, 64)]
    public async Task Long_logos_stay_within_the_picture(int width, int height)
    {
        var logo = (await ReadAsync(width, height, 0, 0, width, height))!;
        Assert.Equal((64, 64), (logo.Width, logo.Height));
        Assert.All(logo.Pixels, value => Assert.Equal(byte.MaxValue, value));
    }

    [Fact]
    public async Task A_logo_without_anything_in_it_stays_as_it_is() => Assert.Equal(48, (await ReadAsync(48, 48, 0, 0, 0, 0))!.Width);

    [Fact]
    public async Task An_absurdly_large_one_is_not_even_opened() =>
        Assert.Null(await ReadAsync(StoreLogo.LargestSide + 1, 1, 0, 0, 1, 1));
}
