using System.Windows.Media;

namespace Stellwerk.Common;

/// <summary>Anything shown with a picture, a name and a line of text: list rows, dialog lines, running programs.</summary>
public class Entry : Observable
{
    ImageSource? _icon;
    string _detail = "";

    public string Title { get; init; } = "";
    public string Detail { get => _detail; set => Set(ref _detail, value); }

    /// <summary>Shown as long as there is no picture.</summary>
    public string Glyph { get; init; } = Glyphs.Program;
    public ImageSource? Icon { get => _icon; set => Set(ref _icon, value); }

    /// <summary>Fills in the picture when it is ready, so that lists never wait for pictures.</summary>
    public Task<ImageSource?> Picture { init => _ = ShowWhenReadyAsync(value); }

    async Task ShowWhenReadyAsync(Task<ImageSource?> picture)
    {
        if (await picture is { } icon) Icon = icon;
    }

    /// <summary>Set for entries that can tell more about themselves.</summary>
    public DetailsPane? Details { get; init; }
}
