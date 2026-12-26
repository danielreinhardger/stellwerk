using System.IO;
using Stellwerk.Common;
using Stellwerk.Core.Apps;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Updates;
using Stellwerk.Details;
using Stellwerk.Lists;

namespace Stellwerk.Tests.Lists;

public class UpdateListTests
{
    static readonly PendingUpdate Driver = new("Contoso Bluetooth Driver", Optional: false, LastError: null);
    static readonly UpdateList List = ListWith(() => throw new InvalidOperationException("winget reported: Blocked. (0x8A15003A)"));

    static UpdateList ListWith(Func<List<WingetRow>> programs, bool isManaged = false) => new(
        new AppDetails(new Journal(Path.Combine(Path.GetTempPath(), "StellwerkTest-none"))),
        new SharedWindowsUpdate(() => new([Driver], RebootRequired: false, Build: "25H2")),
        programs, isManaged);
    static readonly PendingUpdate Failing = new("Security Update (KB1)", Optional: false, LastError: "0x80070002");

    static WingetRow Upgrade(string version) => new("Editor", "Contoso.Editor", version, Available: "3.2", Source: "winget");

    static Notice? NoticeOf(bool rebootRequired, params PendingUpdate[] pending) =>
        UpdateList.NoticeOf(new(new([.. pending], rebootRequired, Build: "25H2"), Problem: null));

    [Fact]
    public void On_a_pc_of_a_company_nothing_is_recommended() =>
        Assert.False(ListWith(() => [], isManaged: true).RowOf(Upgrade("3.1"), program: null).IsRecommended);

    [Fact]
    public void An_update_that_can_be_undone_is_recommended()
    {
        var row = List.RowOf(Upgrade("3.1"), program: null);
        Assert.Equal(("Programs", "3.1 → 3.2", "Contoso.Editor", true), (row.Group.Name, row.State, row.Detail, row.IsRecommended));
        var known = new DesktopProgram("Editor", "Contoso", Icon: null, Folder: null, Bytes: 0, Installed: null);
        Assert.Equal("Contoso  ·  Contoso.Editor", List.RowOf(Upgrade("3.1"), known).Detail);
    }

    [Theory]
    [InlineData("Unknown")]
    [InlineData("< 3.1")]
    public void An_update_from_an_unknown_version_can_be_selected_but_is_not_recommended(string version)
    {
        var row = List.RowOf(Upgrade(version), program: null);
        Assert.Equal((true, false), (row.CanSelect, row.IsRecommended));
        Assert.EndsWith("  ·  The installed version is unknown, so this cannot be undone.", row.Detail);
    }

    [Fact]
    public async Task A_winget_that_fails_is_shown_and_does_not_hide_Windows_updates()
    {
        var sink = new Collector();
        await List.LoadAsync(sink);
        Assert.Equal(["Program updates could not be read", Driver.Title], sink.Rows.Select(r => r.Title));
        var failure = sink.Rows[0];
        Assert.Equal(("winget reported: Blocked. (0x8A15003A)", "Failed", Tone.Bad), (failure.Detail, failure.State, failure.Tone));
        Assert.False(failure.CanSelect);
    }

    [Fact]
    public async Task Nothing_found_leaves_the_list_of_programs_empty()
    {
        var sink = new Collector();
        await ListWith(() => []).LoadAsync(sink);
        Assert.Equal([Driver.Title], sink.Rows.Select(r => r.Title));
    }

    [Fact]
    public void The_change_set_names_the_program_or_counts_them()
    {
        var row = List.RowOf(Upgrade("3.1"), program: null);
        var set = List.Plan([row]);
        Assert.Equal(("Updates", "Update Editor"), (set.Area, set.Title));
        var item = Assert.Single(set.Items);
        Assert.Equal(("winget", "Contoso.Editor", "3.2", "Editor: 3.1 → 3.2"), (item.Op, item.Target, item.After, item.Label));
        Assert.Equal("Update 2 programs", List.Plan([row, row]).Title);
    }

    [Fact]
    public void Updates_of_Windows_are_only_shown()
    {
        var driver = UpdateList.RowOf(Driver);
        Assert.Equal(("Ready to install", "Waiting", Tone.None, Glyphs.Cpu), (driver.Detail, driver.State, driver.Tone, driver.Glyph));
        Assert.Equal((false, null), (driver.CanSelect, driver.Details));
        Assert.Equal("Optional", UpdateList.RowOf(Driver with { Optional = true }).Detail);

        var failing = UpdateList.RowOf(Failing with { Optional = true });
        Assert.Equal(("Failed last time (0x80070002)", "Failing", Tone.Bad, Glyphs.Shield),
            (failing.Detail, failing.State, failing.Tone, failing.Glyph));
    }

    [Fact]
    public void The_notice_tells_the_most_important_thing_about_Windows_Update()
    {
        Assert.Null(NoticeOf(rebootRequired: false));

        var waiting = NoticeOf(rebootRequired: false, Driver, Driver)!;
        Assert.Equal(("2 Windows updates waiting", "Windows 25H2", Tone.None), (waiting.Title, waiting.Text, waiting.Tone));

        var restart = NoticeOf(rebootRequired: true, Driver)!;
        Assert.Equal(("Restart to finish an update", "Windows 25H2", Tone.Warn), (restart.Title, restart.Text, restart.Tone));

        var failing = NoticeOf(rebootRequired: true, Driver, Failing)!;
        Assert.Equal(("A Windows update keeps failing", "Security Update (KB1). Failed last time (0x80070002).", Tone.Bad),
            (failing.Title, failing.Text, failing.Tone));

        var unreadable = UpdateList.NoticeOf(new(State: null, Problem: "No connection."))!;
        Assert.Equal(("Windows Update could not be read", "No connection.", Tone.Warn),
            (unreadable.Title, unreadable.Text, unreadable.Tone));
        Assert.Equal(("Open Windows Update", "ms-settings:windowsupdate"), (unreadable.ButtonText, unreadable.Address));
    }
}
