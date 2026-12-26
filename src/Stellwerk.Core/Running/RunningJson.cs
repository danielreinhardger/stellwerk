using System.Text.Json.Serialization;

namespace Stellwerk.Core.Running;

/// <summary>The list of programs, and the notes about what was used and what the user wants closed.</summary>
[JsonSourceGenerationOptions(WriteIndented = true, PropertyNameCaseInsensitive = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(List<ProgramRule>))]
[JsonSerializable(typeof(UsageLog.Notes))]
[JsonSerializable(typeof(List<string>))]
[JsonSerializable(typeof(StartReport))]
sealed partial class RunningJson : JsonSerializerContext;
