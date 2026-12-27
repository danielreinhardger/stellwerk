using System.Text.Json;
using Stellwerk.Core.Common;

namespace Stellwerk.Core.Privacy;

/// <summary>
/// Remembers what the last check has found, because only administrators can check. The helper forgets it before it changes anything, so
/// it never tells about a state that Stellwerk itself has ended.
/// </summary>
sealed class NoidCheckNote(string folder)
{
    readonly string _file = Path.Combine(folder, "last-check.json");

    /// <summary>Null when there is none, or when it is not for this user.</summary>
    public NoidCheck? Read()
    {
        try { return Json.Read(File.ReadAllText(_file), PrivacyJson.Default.NoidCheck); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidDataException) { return null; }
    }

    public void Write(NoidCheck check) => SafeFile.Write(_file, Json.Write(check, PrivacyJson.Default.NoidCheck));

    public void Forget() => File.Delete(_file);
}
