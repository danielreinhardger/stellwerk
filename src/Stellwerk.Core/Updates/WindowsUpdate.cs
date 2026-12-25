using System.Diagnostics.Eventing.Reader;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Stellwerk.Core.Updates;

/// <param name="LastError">Why Windows could not install it last time, such as "0x800F081F".</param>
public sealed record PendingUpdate(string Title, bool Optional, string? LastError);

public sealed record WindowsUpdateState(List<PendingUpdate> Pending, bool RebootRequired, string Build)
{
    public PendingUpdate? Failing => Pending.Find(u => u.LastError is not null);
}

/// <summary>Reads Windows Update. Installing stays with Windows itself, which handles restarts and rollback.</summary>
public static class WindowsUpdate
{
    /// <summary>Asks Microsoft, which can take 40 seconds.</summary>
    public static WindowsUpdateState Read()
    {
        dynamic searcher = ((dynamic)Create("Microsoft.Update.Session")).CreateUpdateSearcher();
        var errors = LastErrors();
        var pending = new List<PendingUpdate>();
        foreach (dynamic update in searcher.Search("IsInstalled=0 and IsHidden=0").Updates)
        {
            string id = update.Identity.UpdateID;
            string title = update.Title;
            pending.Add(new(title, (bool)update.BrowseOnly, errors.GetValueOrDefault(id)));
        }
        bool reboot = ((dynamic)Create("Microsoft.Update.SystemInfo")).RebootRequired;
        return new(pending, reboot, Build());
    }

    public static string Explain(string error) => error switch
    {
        "0x800F081F" => "Failed last time: Windows did not find a file that it needs for this (0x800F081F). "
            + "Run \"DISM /Online /Cleanup-Image /RestoreHealth\" in a terminal as administrator, which repairs Windows' own files. "
            + "The last step would be a repair install with a matching Windows ISO, which keeps your apps and files.",
        _ => $"Failed last time ({error}).",
    };

    static string Build()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
        return $"{key?.GetValue("DisplayVersion")} (build {key?.GetValue("CurrentBuild")}.{key?.GetValue("UBR")})";
    }

    /// <summary>
    /// How the last attempt of each update ended, by id. Null = it worked. The event log keeps failures that Windows Update's own
    /// history drops.
    /// </summary>
    static Dictionary<string, string?> LastErrors()
    {
        const int installed = 19, failed = 20, enough = 1000;
        const string query = "*[System[Provider[@Name='Microsoft-Windows-WindowsUpdateClient'] and (EventID=19 or EventID=20)]]";
        var errors = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var reader = new EventLogReader(new EventLogQuery("System", PathType.LogName, query) { ReverseDirection = true });
            for (var n = 0; n < enough && reader.ReadEvent() is { } entry; n++)
            {
                using (entry)
                {
                    var values = entry.Properties;
                    if (entry.Id == failed && values.Count > 2)
                        errors.TryAdd($"{values[2].Value}", $"0x{Convert.ToInt64(values[0].Value) & 0xFFFFFFFF:X8}");
                    else if (entry.Id == installed && values.Count > 1) errors.TryAdd($"{values[1].Value}", null);
                }
            }
        }
        catch (Exception e) when (e is EventLogException or UnauthorizedAccessException or FormatException)
        {
            /* the list still works without the reasons */
        }
        return errors;
    }

    static object Create(string programId) =>
        Activator.CreateInstance(Type.GetTypeFromProgID(programId) ?? throw new COMException($"{programId} is not available."))!;
}
