using System.Text.Json.Serialization;
using Stellwerk.Core.Common;

namespace Stellwerk.Core.Topics;

/// <summary>
/// Something that Windows does in several places at once, such as telemetry. Except for the tasks, its parts are on the other lists.
/// </summary>
/// <param name="Lose">What no longer works without it.</param>
/// <param name="Apps">Packages and programs in apps.json. Only these can be uninstalled.</param>
/// <param name="Services">Names in services.json.</param>
/// <param name="Tasks">Scheduled tasks of Windows, with their folders.</param>
/// <param name="Settings">Ids in settings.json.</param>
public sealed record Topic(string Id, string Title, string What, string Lose, string Glyph,
    string[] Apps, string[] Services, string[] Tasks, string[] Settings);

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNameCaseInsensitive = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(List<Topic>))]
sealed partial class TopicsJson : JsonSerializerContext;

/// <summary>Never remove a task from topics.json: undo needs it.</summary>
public static class TopicCatalog
{
    public static IReadOnlyList<Topic> Topics { get; } = Json.Resource("topics.json", TopicsJson.Default.ListTopic);

    public static bool HasTask(string path) => Topics.Any(t => t.Tasks.Contains(path, StringComparer.OrdinalIgnoreCase));
}
