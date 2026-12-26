using System.Diagnostics.Eventing.Reader;
using Microsoft.Win32;
using Stellwerk.Core.Pc;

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
        try { return Ask(); }
        catch (Exception e) when (ComClass.Explain(e) is { } explained) { throw explained; }
    }

    static WindowsUpdateState Ask()
    {
        var searcher = ((IUpdateSession)ComClass.Create(IUpdateSession.Kind, "Microsoft.Update.Session")).CreateUpdateSearcher();
        var errors = LastErrors();
        var pending = new List<PendingUpdate>();
        var found = searcher.Search("IsInstalled=0 and IsHidden=0").GetUpdates();
        for (var n = 0; n < found.GetCount(); n++)
        {
            var update = (IUpdate3)found.GetItem(n);
            pending.Add(new(update.GetTitle(), update.GetBrowseOnly(), errors.GetValueOrDefault(update.GetIdentity().GetUpdateId())));
        }
        var reboot = ((ISystemInformation)ComClass.Create(ISystemInformation.Kind, "Microsoft.Update.SystemInfo")).GetRebootRequired();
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
}
