using System.Collections.ObjectModel;
using System.ComponentModel;
using Stellwerk.Common;
using Stellwerk.Core.Apps;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Services;
using Stellwerk.Core.Settings;
using Stellwerk.Core.Updates;
using Stellwerk.Shell;

namespace Stellwerk.Home;

/// <summary>Something worth a look.</summary>
/// <param name="open">What a click does.</param>
public sealed class Hint(string glyph, Tone tone, string title, string detail, Action open)
{
    public string Glyph => glyph;
    public Tone Tone => tone;
    public string Title => title;
    public string Detail => detail;
    public void Open() => open();
}

/// <summary>Finds what else deserves attention. Some answers take a while, so each hint appears when it is ready.</summary>
/// <param name="programUpdates">Asks winget, unless a test hands in something else.</param>
public sealed class HintList(Journal journal, SharedWindowsUpdate windowsUpdate, IDialog dialog, INavigator navigator,
    Func<IReadOnlyCollection<WingetRow>>? programUpdates = null)
{
    static readonly TimeSpan BetweenLooks = TimeSpan.FromMinutes(10);

    readonly Func<IReadOnlyCollection<WingetRow>> _programUpdates = programUpdates ?? Winget.Upgrades;
    DateTime _looked;

    public ObservableCollection<Hint> Hints { get; } = [];

    /// <summary>Does nothing when the last look was only a few minutes ago.</summary>
    public async Task LookAsync(bool canSleepDeeply)
    {
        if (DateTime.UtcNow - _looked < BetweenLooks) return;
        _looked = DateTime.UtcNow;
        Hints.Clear();
        ShowServices(await Task.Run(() => ServiceReport.ChangedBack(journal.Read())));
        ShowSettings(await Task.Run(() => SettingCatalog.ChangedBack(journal.Read())));
        if (!canSleepDeeply) ShowSleep();
        await Task.WhenAll(LookForProgramUpdatesAsync(), LookAtWindowsUpdateAsync());
    }

    internal void ShowServices(IReadOnlyCollection<ServiceRule> changedBack)
    {
        if (changedBack.Count == 0) return;
        Hints.Add(new(Glyphs.Warning, Tone.Warn,
            $"{Format.Count(changedBack.Count, "service")} changed back since your last tuning",
            $"{string.Join(", ", changedBack.Select(r => r.Name))}. Updates often reset these.",
            GoTo(PageId.Services)));
    }

    internal void ShowSettings(IReadOnlyCollection<SettingRule> changedBack)
    {
        if (changedBack.Count == 0) return;
        var them = changedBack.Count == 1 ? "it" : "them";
        Hints.Add(new(Glyphs.Warning, Tone.Warn,
            $"{Format.Count(changedBack.Count, "Windows setting")} changed back since you set {them}",
            $"{string.Join(", ", changedBack.Select(r => r.Title))}. Updates often reset these.",
            GoTo(PageId.Settings)));
    }

    void ShowSleep() => Hints.Add(new(Glyphs.Moon, Tone.Warn, "Your CPU never goes into deep sleep",
        "The BIOS offers Windows only the lightest sleep state. That costs power whenever the PC has little to do.",
        () => _ = dialog.AskAsync(HowToSleepDeeper)));

    async Task LookForProgramUpdatesAsync()
    {
        int count;
        try { count = (await Task.Run(_programUpdates)).Count; }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception or TimeoutException)
        {
            return;     // without winget there is nothing to tell
        }
        if (count == 0) return;
        Hints.Add(new(Glyphs.Updates, Tone.None, $"{Format.Count(count, "program update")} available",
            "You choose which ones to install.", GoTo(PageId.Updates)));
    }

    /// <summary>These go first, because nothing else on the list is as pressing.</summary>
    async Task LookAtWindowsUpdateAsync()
    {
        if ((await windowsUpdate.AskAsync()).State is not { } state) return;
        if (state.Failing is { } failing)
        {
            navigator.SetBadge(PageId.Updates, "!");
            Hints.Insert(0, new(Glyphs.Error, Tone.Bad, "A Windows update keeps failing",
                $"{failing.Title}. {WindowsUpdate.Explain(failing.LastError!)}", GoTo(PageId.Updates)));
        }
        else if (state.RebootRequired)
        {
            Hints.Insert(0, new(Glyphs.Warning, Tone.Warn, "Restart to finish an update", $"Windows {state.Build}",
                GoTo(PageId.Updates)));
        }
    }

    Action GoTo(PageId page) => () => navigator.Go(page);

    static readonly Question HowToSleepDeeper = new("Let the CPU sleep deeper",
        "Between two tasks, a CPU can switch off parts of itself. The BIOS of this PC offers Windows only the first of these sleep "
        + "states (C1), so the deeper ones are never reached, however few programs run.\n\n"
        + "Only the BIOS can change that. Some mainboards switch them off together with overclocking or gaming profiles.",
        "Close",
        [
            new Entry
            {
                Glyph = Glyphs.Restart,
                Title = "Open the BIOS",
                Detail = "Restart and press Del while the PC starts. On some PCs it is F2.",
            },
            new Entry
            {
                Glyph = Glyphs.Settings,
                Title = "Look for C-States",
                Detail = "Usually in the advanced CPU settings, as C-States Control, with C6/C7 and C8 below it. "
                    + "Set them to Enabled. Note the old values first.",
            },
            new Entry
            {
                Glyph = Glyphs.Check,
                Title = "Check it here",
                Detail = "Deep sleep on the Home page should then be well above zero. "
                    + "If the PC becomes unstable, set the old values again.",
            },
        ],
        isInfo: true);
}
