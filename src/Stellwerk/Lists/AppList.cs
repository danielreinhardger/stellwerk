using Stellwerk.Common;
using Stellwerk.Core.Apps;
using Stellwerk.Details;

namespace Stellwerk.Lists;

public sealed class AppList(AppDetails details, bool isManaged = false) : ListSource
{
    const int FoldersAtOnce = 3;
    static readonly RowGroup Unwanted = new("Often unwanted"), Store = new("Apps from the Store"), Desktop = new("Desktop programs");

    /// <summary>winget knows the id and the version, Windows knows the rest.</summary>
    sealed record Installed(DesktopProgram Program, WingetRow Winget);

    public override string Title => "Apps";
    public override string Intro => "Remove what you no longer use. Runtimes and parts that other programs need are not listed.";
    public override string SearchHint => "Search apps";
    public override string Verb => "Uninstall";
    public override string DialogText => "Undo installs the app again, but settings and data stored inside it are gone for good. "
        + "Back up anything you want to keep first.";
    public override string EmptyText => "No removable apps found.";
    public override IReadOnlyList<RowGroup> Groups { get; } = [Unwanted, Store, Desktop];
    public override bool Sorts => true;

    protected override string TitleOf(IReadOnlyList<Row> rows) =>
        rows.Count == 1 ? $"Uninstall {rows[0].Title}" : $"Uninstall {rows.Count} apps";

    public override async Task LoadAsync(IListSink sink)
    {
        if (isManaged) sink.ShowNotice(Managed);
        sink.ShowWaiting("Reading apps…");
        var desktop = Task.Run(ReadDesktopPrograms);        // takes longer, so it starts at the same time
        var apps = await Task.Run(StoreApps.Removable);
        var rows = apps.ConvertAll(RowOf);
        sink.ShowRows("store", rows);

        sink.ShowWaiting("Reading desktop programs…");
        sink.ShowRows("desktop", (await desktop).ConvertAll(p => RowOf(p.Program, p.Winget)));
        _ = AddSizesAsync(rows, apps);
    }

    static List<Installed> ReadDesktopPrograms()
    {
        var known = DesktopPrograms.Read();
        var found = new List<Installed>();
        foreach (var row in Winget.Installed().Where(r => !DesktopPrograms.HasToStay(r.Name, r.Id)))
            if (known.Match(row.Name) is { } program) found.Add(new(program, row));
        return [.. found.DistinctBy(p => p.Winget.Id)];
    }

    /// <summary>Adding up thousands of files takes a while, so sizes appear one by one when the list is already there.</summary>
    static async Task AddSizesAsync(IReadOnlyList<Row> rows, IReadOnlyList<StoreApp> apps)
    {
        using var turns = new SemaphoreSlim(FoldersAtOnce);
        await Task.WhenAll(rows.Zip(apps, AddSizeAsync));

        async Task AddSizeAsync(Row row, StoreApp app)
        {
            await turns.WaitAsync();
            try { row.Size = await Task.Run(() => StoreApps.SizeOf(app.Folder)); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* the list works without it */ }
            finally { turns.Release(); }
        }
    }

    internal Row RowOf(StoreApp app) => new(app.Rule is null ? Store : Unwanted)
    {
        Title = app.Label,
        Detail = app.Rule is null ? Origin(app.Publisher, app.Version, app.Installed) : Reason(app.Rule),
        Picture = Icons.ForPackage(app.Family),
        IsRecommended = !isManaged && app.Rule?.Recommended == true,
        Date = app.Installed,
        Change = () => StoreAppOperation.PlanRemoval(app),
        Details = new(() => details.OfStoreApp(app)),
    };

    internal Row RowOf(DesktopProgram program, WingetRow winget) => RowOf(program, winget, AppCatalog.RuleFor(winget.Id));

    Row RowOf(DesktopProgram program, WingetRow winget, AppRule? rule) => new(rule is null ? Desktop : Unwanted)
    {
        Title = program.Name,
        Detail = rule?.Why ?? Origin(program.Publisher, winget.Version, program.Installed),
        IsRecommended = !isManaged && rule?.Recommended == true,
        Picture = Icons.ForProgram(program),
        Date = program.Installed,
        Size = program.Bytes,
        Change = () => WingetOperation.PlanRemoval(winget.Id, program.Name),
        Details = new(() => details.OfDesktopProgram(program, winget)),
    };

    static string Reason(AppRule rule) => rule.Why + (rule.StoreId is null ? " Windows may not be able to bring it back." : "");

    static string Origin(string? publisher, string version, DateTime? installed) =>
        string.Join("  ·  ", new[] { publisher, version, installed?.ToString("d") }.Where(text => !string.IsNullOrWhiteSpace(text)));
}
