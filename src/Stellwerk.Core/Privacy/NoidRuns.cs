using System.Globalization;
using System.Text.Json.Serialization;
using Stellwerk.Core.Common;

namespace Stellwerk.Core.Privacy;

/// <summary>
/// What the helper itself knows about each run of noid-privacy. An undo record can name any backup, and after an interruption it names
/// none, so this tells which backup belongs to which run and to whom. Only administrators can write here.
/// </summary>
sealed class NoidRuns(string folder)
{
    /// <param name="Present">The backups that were there before.</param>
    /// <param name="Backup">Set when the run has finished and made one.</param>
    /// <param name="End">Null when it was interrupted.</param>
    public sealed record Run(string? User, string Modules, DateTime Begin, List<string> Present, string? Backup = null,
        DateTime? End = null);

    /// <param name="id">The start time from the undo record, which nobody else has.</param>
    public Run Begin(string id, string? user, string modules, List<string> present)
    {
        var run = new Run(user, modules, DateTime.UtcNow, present);
        Save(id, run);
        return run;
    }

    public void Finish(string id, Run run, string? backup) => Save(id, run with { Backup = backup, End = DateTime.UtcNow });

    void Save(string id, Run run)
    {
        var file = FileOf(id) ?? throw new InvalidOperationException("This run has no time.");
        SafeFile.Write(file, Json.Write(run, PrivacyJson.Default.Run));
    }

    /// <summary>
    /// The backup of a run, or null when there is none that surely belongs to it and to this user.
    /// </summary>
    /// <param name="noted">What the undo record says. Version 0.1 kept no notes here, so then that has to do.</param>
    /// <param name="all">Every backup there is.</param>
    public string? BackupOf(string? id, string? user, string modules, string? noted, IReadOnlyCollection<string> all)
    {
        var runs = Read();
        if (id is not null && FileOf(id) is { } file && runs.GetValueOrDefault(file) is { } mine)
        {
            if (mine.User != user || mine.Modules != modules) return null;
            var backup = BackupOf(mine, runs.Values, all);
            return noted is null || IsSame(noted, backup) ? backup : null;
        }
        var belongsToAnother = runs.Values.Any(run => IsSame(noted, BackupOf(run, runs.Values, all)));
        return noted is not null && !belongsToAnother && all.Contains(noted, StringComparer.OrdinalIgnoreCase) ? noted : null;
    }

    static bool IsSame(string? one, string? other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);

    /// <summary>An interrupted run has what is new since it began and was made before the next run began.</summary>
    static string? BackupOf(Run mine, IEnumerable<Run> runs, IEnumerable<string> all)
    {
        if (mine.End is not null) return mine.Backup;
        var next = runs.Where(run => run.Begin > mine.Begin).Select(run => run.Begin).DefaultIfEmpty(DateTime.MaxValue).Min();
        return all.Except(mine.Present, StringComparer.OrdinalIgnoreCase)
            .Where(backup => Directory.GetCreationTimeUtc(backup) is var made && made >= mine.Begin && made < next)
            .MinBy(Directory.GetCreationTimeUtc);
    }

    Dictionary<string, Run> Read() => !Directory.Exists(folder) ? [] : Directory.EnumerateFiles(folder, "*.json")
        .ToDictionary(file => file, file => Json.Read(File.ReadAllText(file), PrivacyJson.Default.Run), StringComparer.OrdinalIgnoreCase);

    /// <summary>Null when the id is no time, because it becomes a file name.</summary>
    string? FileOf(string id) => DateTime.TryParse(id, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var time)
        ? Path.Combine(folder, FormattableString.Invariant($"{time.Ticks}.json"))
        : null;
}

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNameCaseInsensitive = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(NoidRuns.Run))]
[JsonSerializable(typeof(NoidCheck))]
sealed partial class PrivacyJson : JsonSerializerContext;
