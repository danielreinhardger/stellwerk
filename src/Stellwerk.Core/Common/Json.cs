using System.Text.Json;
using System.Text.Json.Serialization;

namespace Stellwerk.Core.Common;

/// <summary>The one JSON format for undo records, plans, notes and the built-in lists.</summary>
public static class Json
{
    static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string Write<T>(T value) => JsonSerializer.Serialize(value, Options);

    public static T Read<T>(string text) =>
        JsonSerializer.Deserialize<T>(text, Options) ?? throw new InvalidDataException("Empty JSON");

    /// <summary>One of the lists in the Catalog folder, which are part of this file.</summary>
    public static T Resource<T>(string name)
    {
        using var stream = typeof(Json).Assembly.GetManifestResourceStream(name) ?? throw new FileNotFoundException(name);
        return JsonSerializer.Deserialize<T>(stream, Options)!;
    }
}
