using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Stellwerk.Core.Common;

/// <summary>
/// Undo records, plans, notes and the built-in lists as JSON. How a type is written is worked out when Stellwerk is built, because a
/// program that is compiled in advance cannot examine its types while it runs. So each part has a context next to its types that names
/// what it stores. All of them have to choose the same format, which a test checks.
/// </summary>
public static class Json
{
    public static string Write<T>(T value, JsonTypeInfo<T> type) => JsonSerializer.Serialize(value, type);

    public static T Read<T>(string text, JsonTypeInfo<T> type) =>
        JsonSerializer.Deserialize(text, type) ?? throw new InvalidDataException("Empty JSON");

    /// <summary>One of the lists in the Catalog folder, which are part of this file.</summary>
    public static T Resource<T>(string name, JsonTypeInfo<T> type)
    {
        using var stream = typeof(Json).Assembly.GetManifestResourceStream(name) ?? throw new FileNotFoundException(name);
        return JsonSerializer.Deserialize(stream, type)!;
    }
}
