namespace Stellwerk.Core.Common;

/// <summary>
/// Where Stellwerk keeps the files of one user. Not in ProgramData, where every user of the PC could plant undo records and downloads.
/// The elevated helper may run under another account, so it gets told full paths and never asks here.
/// </summary>
public sealed record DataFolder(string Root)
{
    public string Journal => Path.Combine(Root, "journal");
    public string Cache => Path.Combine(Root, "cache");
    public string Plans => Path.Combine(Root, "plans");
    public string UsageNotes => Path.Combine(Root, "usage.json");
    public string AfterStartChoice => Path.Combine(Root, "after-start.json");
    public string AfterStartReport => Path.Combine(Root, "after-start-last.json");

    /// <summary>STELLWERK_DATA replaces the usual place, for tests.</summary>
    public static DataFolder Default => new(Environment.GetEnvironmentVariable("STELLWERK_DATA") is { Length: > 0 } other
        ? other
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Stellwerk"));
}
