namespace Stellwerk.Common;

/// <summary>A small picture without anything of the window, so that it can be read in the background and be tested.</summary>
/// <param name="pixels">Row by row from the top left: blue, green, red, opacity. The colours are already multiplied by the opacity.</param>
public sealed class Picture(int width, int height, byte[] pixels)
{
    public const int BytesPerPixel = 4, Opacity = 3;

    public int Width => width;
    public int Height => height;
    public byte[] Pixels => pixels;
}
