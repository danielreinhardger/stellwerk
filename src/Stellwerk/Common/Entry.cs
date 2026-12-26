namespace Stellwerk.Common;

/// <summary>Anything shown with a picture, a name and a line of text: list rows, dialog lines, running programs.</summary>
public partial class Entry : Observable
{
    Picture? _icon;
    string _detail = "";

    // "internal", because the compiler for pages wants to be able to set whatever is public.
    public string Title { get; internal init; } = "";
    public string Detail { get => _detail; set => Set(ref _detail, value); }

    /// <summary>Shown as long as there is no picture.</summary>
    public string Glyph { get; internal init; } = Glyphs.Program;
    public Picture? Icon { get => _icon; set => Set(ref _icon, value); }

    /// <summary>Fills in the picture when it is ready, so that lists never wait for pictures.</summary>
    internal Task<Picture?> Picture { init => _ = ShowWhenReadyAsync(value); }

    async Task ShowWhenReadyAsync(Task<Picture?> picture)
    {
        if (await picture is { } icon) Icon = icon;
    }

    /// <summary>Set for entries that can tell more about themselves.</summary>
    public DetailsPane? Details { get; internal init; }
}
