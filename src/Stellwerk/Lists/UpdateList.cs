using System.ComponentModel;
using System.Windows.Media;
using Stellwerk.Common;
using Stellwerk.Core.Apps;
using Stellwerk.Core.Updates;
using Stellwerk.Details;

namespace Stellwerk.Lists;

/// <param name="programUpdates">Asks winget, unless a test hands in something else.</param>
public sealed class UpdateList(AppDetails details, SharedWindowsUpdate windowsUpdate, Func<List<WingetRow>>? programUpdates = null,
    bool isManaged = false) : ListSource
{
    static readonly RowGroup Programs = new("Programs"), Windows = new("Windows");
    static readonly Task<ImageSource?> NoPicture = Task.FromResult<ImageSource?>(null);
    readonly Func<List<WingetRow>> _programUpdates = programUpdates ?? Winget.Upgrades;
    bool _wasLoaded;

    public override string Title => "Updates";
    public override string Intro => "Programs are updated through winget. Windows installs its own updates.";
    public override string SearchHint => "Search updates";
    public override string Verb => "Update";
    public override string DialogText => "Close these programs first. Some installers ask for approval themselves. "
        + "Undo tries to put the old version back, but not every installer allows that. "
        + "By updating a program you accept its licence terms.";
    public override string EmptyText => "No updates found.";
    public override IReadOnlyList<RowGroup> Groups { get; } = [Programs, Windows];

    protected override string TitleOf(IReadOnlyList<Row> rows) =>
        rows.Count == 1 ? $"Update {rows[0].Title}" : $"Update {rows.Count} programs";

    public override async Task LoadAsync(IListSink sink)
    {
        sink.ShowWaiting("Looking for program updates…");
        // At the first visit the answer that Home got is good enough. Whoever refreshes wants a new one.
        var windows = windowsUpdate.AskAsync(again: _wasLoaded);
        _wasLoaded = true;
        sink.ShowRows("programs", await ReadProgramsAsync());

        sink.ShowWaiting("Asking Windows Update, this can take a minute…");
        var answer = await windows;
        sink.ShowNotice(NoticeOf(answer) ?? (isManaged ? Managed : null));
        sink.ShowRows("windows", answer.State?.Pending.ConvertAll(RowOf) ?? []);
    }

    /// <summary>A failure becomes a row, so the page neither says that everything is up to date nor leaves out Windows' updates.</summary>
    async Task<List<Row>> ReadProgramsAsync()
    {
        try
        {
            var (upgrades, known) = await Task.Run(() => (_programUpdates(), DesktopPrograms.Read()));
            return upgrades.ConvertAll(row => RowOf(row, known.Match(row.Name)));
        }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception or TimeoutException)
        {
            return [Unreadable(e.Message)];
        }
    }

    static Row Unreadable(string reason) => new()
    {
        Title = "Program updates could not be read",
        Detail = reason,
        Glyph = Glyphs.Error,
        Group = Programs,
        State = "Failed",
        Tone = Tone.Bad,
    };

    /// <param name="program">Null when Windows does not list the program.</param>
    internal Row RowOf(WingetRow row, DesktopProgram? program)
    {
        var isExact = WingetRow.IsExact(row.Version);
        return new()
        {
            Title = row.Name,
            // The id says what winget will really install, whatever the program calls itself.
            Detail = !isExact ? $"{row.Id}  ·  The installed version is unknown, so this cannot be undone."
                : program?.Publisher is { } publisher ? $"{publisher}  ·  {row.Id}"
                : row.Id,
            Picture = program is null ? NoPicture : Icons.ForProgram(program),
            Group = Programs,
            State = $"{row.Version} → {row.Available}",
            IsRecommended = isExact && !isManaged,
            Change = () => WingetOperation.PlanUpdate(row),
            Details = new(() => details.OfUpdate(row, program)),
        };
    }

    /// <summary>Windows installs these itself, so they cannot be selected.</summary>
    internal static Row RowOf(PendingUpdate update) => new()
    {
        Title = update.Title,
        Detail = update.LastError is { } error ? $"Failed last time ({error})" : update.Optional ? "Optional" : "Ready to install",
        Glyph = update.Title.Contains("Driver", StringComparison.OrdinalIgnoreCase) ? Glyphs.Cpu : Glyphs.Shield,
        Group = Windows,
        State = update.LastError is null ? "Waiting" : "Failing",
        Tone = update.LastError is null ? Tone.None : Tone.Bad,
    };

    /// <summary>The most important thing about Windows Update, or null when nothing is waiting.</summary>
    internal static Notice? NoticeOf(WindowsUpdateAnswer answer)
    {
        if (answer.State is not { } state) return About("Windows Update could not be read", answer.Problem ?? "", Tone.Warn);
        if (state.Failing is { } update)
            return About("A Windows update keeps failing", $"{update.Title}. {WindowsUpdate.Explain(update.LastError!)}", Tone.Bad);
        if (state.RebootRequired) return About("Restart to finish an update", $"Windows {state.Build}", Tone.Warn);
        if (state.Pending.Count == 0) return null;
        return About($"{Format.Count(state.Pending.Count, "Windows update")} waiting", $"Windows {state.Build}", Tone.None);

        static Notice About(string title, string text, Tone tone) =>
            new(title, text, tone, "Open Windows Update", "ms-settings:windowsupdate");
    }
}
