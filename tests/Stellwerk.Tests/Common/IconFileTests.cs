using Stellwerk.Common;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Common;

public sealed class IconFileTests : TemporaryFolder
{
    const int Size = 48;

    /// <summary>An icon file with one picture in one colour.</summary>
    /// <param name="colour">Blue, green, red and, with four values, opacity.</param>
    /// <param name="cutOut">Rows from the top in which the mask lets the background through.</param>
    string Icon(byte[] colour, int cutOut = 0)
    {
        var file = Path.Combine(Folder, $"{Guid.NewGuid():N}.ico");
        var (row, maskRow) = (Size * colour.Length, (Size + 31) / 32 * 4);
        using var icon = new BinaryWriter(File.Create(file));
        foreach (short value in new[] { 0, 1, 1 }) icon.Write(value);       // it is an icon, with one picture
        icon.Write([Size, Size, 0, 0]);
        foreach (short value in new[] { 1, 8 * colour.Length }) icon.Write(value);
        foreach (var value in new[] { 40 + (row + maskRow) * Size, 22 }) icon.Write(value);     // its length and where it begins
        foreach (var value in new[] { 40, Size, 2 * Size }) icon.Write(value);      // the height counts the mask as well
        foreach (short value in new[] { 1, 8 * colour.Length }) icon.Write(value);
        for (var n = 0; n < 6; n++) icon.Write(0);
        for (var n = 0; n < Size * Size; n++) icon.Write(colour);
        for (var y = Size - 1; y >= 0; y--)     // from the bottom up
            for (var n = 0; n < maskRow; n++) icon.Write(y < cutOut ? byte.MaxValue : (byte)0);
        return file;
    }

    static byte[] PixelAt(Picture picture, int x, int y) =>
        picture.Pixels.AsSpan((y * picture.Width + x) * Picture.BytesPerPixel, Picture.BytesPerPixel).ToArray();

    [Fact]
    public void Colours_are_multiplied_by_their_opacity()
    {
        var picture = IconFile.Read(Icon([200, 100, 50, 128]))!;
        Assert.Equal((Size, Size), (picture.Width, picture.Height));
        Assert.Equal([100, 50, 25, 128], PixelAt(picture, 10, 10));
    }

    [Fact]
    public void Old_icons_without_opacity_are_cut_out_by_their_mask()
    {
        var picture = IconFile.Read(Icon([200, 100, 50], cutOut: 12))!;
        Assert.Equal([0, 0, 0, 0], PixelAt(picture, 20, 5));
        Assert.Equal([200, 100, 50, 255], PixelAt(picture, 20, 30));
    }

    [Theory]
    [InlineData("{0}")]
    [InlineData("\"{0}\"")]
    [InlineData("{0},0")]
    [InlineData("\"{0}\",0")]
    public void A_file_can_be_written_as_the_registry_has_it(string form) =>
        Assert.NotNull(IconFile.Read(string.Format(form, Icon([1, 2, 3, 255]))));

    [Fact]
    public void Variables_are_filled_in() => Assert.NotNull(IconFile.Read(@"%SystemRoot%\explorer.exe,0"));

    [Fact]
    public void Without_an_icon_there_is_no_picture()
    {
        var text = Path.Combine(Folder, "a.txt");
        File.WriteAllText(text, "text");
        Assert.Null(IconFile.Read(text));
        Assert.Null(IconFile.Read(Path.Combine(Folder, "missing.exe")));
        Assert.Null(IconFile.Read(@"%SystemRoot%\explorer.exe,9999"));
    }
}
