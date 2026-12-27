using Stellwerk.Core.Pc;
using Stellwerk.Core.Running;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Running;

/// <summary>What counts as a background program, and how it is judged, without a look at the real PC.</summary>
public class BackgroundProgramsTests
{
    const int Shell = 11, Program = 21, Child = 31, Another = 41;
    /// <summary>Where every made-up program is, unless a test says otherwise.</summary>
    const string Folder = @"C:\No such folder\";

    static readonly ProcessEntry Explorer = Sample.Process(Shell, 0, "explorer.exe", 90);
    static readonly ProcessEntry Me = Sample.Process(Environment.ProcessId, Shell, "Stellwerk.exe");

    static readonly ProgramRule Tool = new("tool", "Known tool", "What it does.", "When it returns.", Glyph: "E9D9");
    static readonly ProgramRule Helper = new("helper", "Known helper", "Helps.", "Later.", UsedWith: ["viewer", "editor"]);
    static readonly ProgramRule Worker = new("worker", "Left-over worker", "Waits.", "Later.", Leftover: true);
    static readonly ProgramRule Server = new("python", "Known server", "Serves.", "Later.", CommandLine: "mcp");
    static readonly ProgramRule Keyboard = new("keyboard", "Known keyboard", "Types.", "Later.", ForTouch: true);
    static readonly ProgramRule Recorder = new("recorder", "Known recorder", "Records.", "Later.", Standalone: true);

    readonly FakeFacts _facts = new();
    readonly ActivityMonitor _activity = new();
    readonly HashSet<int> _services = [], _withWindow = [];

    List<RunningItem> Find(params ProcessEntry[] others) => FindIn([Explorer, Me, .. others]);

    List<RunningItem> FindIn(IEnumerable<ProcessEntry> processes) =>
        new BackgroundPrograms(_facts, _activity, [Tool, Helper, Worker, Server, Recorder, Keyboard])
            .Find(new(processes), _services, _withWindow);

    static ProcessEntry Running(string name, int pid = Program, int parent = Shell, double minutesOld = 60) =>
        Sample.Process(pid, parent, name, minutesOld);

    /// <summary>A program that another one started.</summary>
    static ProcessEntry StartedBy(int parent, string name, int pid = Child) => Running(name, pid, parent, minutesOld: 5);

    /// <summary>Takes two looks, one second apart. In between, one process works and wakes up.</summary>
    void LetWork(ProcessEntry process, long cpuMs, long wakes)
    {
        var start = DateTime.UtcNow;
        _activity.Look(new([process]), start);
        var later = process with { CpuMs = process.CpuMs + cpuMs, Switches = process.Switches + wakes };
        _activity.Look(new([later]), start.AddSeconds(1));
    }

    sealed class FakeFacts : IProgramFacts
    {
        /// <summary>By process id.</summary>
        public Dictionary<int, string?> Paths { get; } = [];
        public Dictionary<int, string> CommandLines { get; } = [];

        public string? PathOf(ProcessEntry process) => Paths.GetValueOrDefault(process.Pid, Folder + process.Name);
        public string? CommandLineOf(ProcessEntry process) => CommandLines.GetValueOrDefault(process.Pid);
        public string OriginOf(string path) => "Origin of " + path;
        public bool HasTouch { get; set; }
    }

    [Fact]
    public void Known_program_that_does_nothing_is_idle()
    {
        var tool = Running("Tool.exe") with { Memory = 30 };
        var child = StartedBy(Program, "child.exe") with { Memory = 12 };
        var item = Assert.Single(Find(tool, child));
        Assert.Equal((RunState.Idle, null, null), (item.State, item.Why, item.By));
        Assert.Equal(("Known tool", "What it does.", "When it returns."), (item.Name, item.What, item.Back));
        Assert.Equal((@"app:c:\no such folder\tool.exe", Folder + "Tool.exe", Tool), (item.Id, item.File, item.Rule));
        Assert.Equal(("E9D9", Folder + "Tool.exe"), (item.Glyph, item.Picture));
        Assert.Equal([tool, child], item.Processes);
        Assert.Equal((42, tool.Created), (item.Memory, item.Since));
        Assert.False(item.IsService);
    }

    /// <summary>It is a part of Windows, so it is not even listed where people may need it.</summary>
    [Fact]
    public void The_touch_keyboard_is_only_offered_without_a_touch_screen()
    {
        var keyboard = Running("keyboard.exe");
        _facts.Paths[Program] = Environment.ExpandEnvironmentVariables(@"%CommonProgramFiles%\microsoft shared\ink\keyboard.exe");
        var item = Assert.Single(Find(keyboard));
        Assert.Equal((RunState.Idle, Keyboard), (item.State, item.Rule));
        _facts.HasTouch = true;
        Assert.Empty(Find(keyboard));
    }

    [Fact]
    public void Known_program_is_in_use_while_it_or_something_it_started_works()
    {
        var child = StartedBy(Program, "child.exe");
        LetWork(child, cpuMs: 500, wakes: 7);
        var item = Assert.Single(Find(Running("tool.exe"), child));
        Assert.Equal((RunState.InUse, "Working right now", null), (item.State, item.Why, item.By));
        Assert.Equal(7, item.Wakes);
    }

    [Fact]
    public void Known_program_is_in_use_while_a_companion_runs()
    {
        var editor = Running("Editor.exe", Another);
        _withWindow.Add(Another);
        var item = Assert.Single(Find(Running("helper.exe"), editor));
        Assert.Equal(RunState.InUse, item.State);
        Assert.Equal(("Used by Editor", "Editor"), (item.Why, item.By?.Name));

        Assert.Equal(RunState.Idle, Assert.Single(Find(Running("helper.exe"))).State);
    }

    [Fact]
    public void Standalone_program_counts_for_itself_even_when_a_service_started_it()
    {
        var service = Running("vendor.exe", Another);
        var recorder = StartedBy(Another, "recorder.exe", Program);
        var part = StartedBy(Program, "part.exe");
        var other = StartedBy(Another, "tool.exe", pid: 51);        // still counts for the service
        _services.Add(Another);
        var item = Assert.Single(Find(service, recorder, part, other));
        Assert.Equal((Recorder, RunState.Idle), (item.Rule, item.State));
        Assert.Equal([recorder, part], item.Processes);
    }

    [Fact]
    public void Leftovers_only_count_when_the_program_that_started_them_is_gone()
    {
        Assert.Equal(Worker, Assert.Single(Find(Running("worker.exe", parent: 99))).Rule);
        // Its parent's id now belongs to a younger program.
        var reused = Find(Running("worker.exe", parent: Another), Running("tool.exe", Another, minutesOld: 5));
        Assert.Equal([Tool, Worker], reused.Select(i => i.Rule).OrderBy(r => r?.Name));
    }

    [Fact]
    public void A_leftover_with_a_living_parent_is_nothing_special()
    {
        var startedByShell = Assert.Single(Find(Running("worker.exe")));
        Assert.Equal((RunState.Unknown, null), (startedByShell.State, startedByShell.Rule));

        var partOfTool = Assert.Single(Find(Running("tool.exe"), StartedBy(Program, "worker.exe")));
        Assert.Equal(Tool, partOfTool.Rule);
    }

    [Theory]
    [InlineData("python -m MCP_server", true)]
    [InlineData("python train.py", false)]
    [InlineData(null, false)]       // Windows does not tell
    public void Command_line_decides_when_the_rule_asks_for_it(string? commandLine, bool applies)
    {
        if (commandLine is not null) _facts.CommandLines[Program] = commandLine;
        var item = Assert.Single(Find(Running("python.exe")));
        Assert.Equal(applies ? Server : null, item.Rule);
        Assert.Equal(applies ? RunState.Idle : RunState.Unknown, item.State);
        Assert.Equal(@"app:c:\no such folder\python.exe" + (applies ? "mcp" : ""), item.Id);
    }

    [Fact]
    public void Unknown_program_is_shown_for_the_user_to_judge()
    {
        var process = Running("mystery.exe");
        LetWork(process, cpuMs: 500, wakes: 3);
        var item = Assert.Single(Find(process));
        Assert.Equal((RunState.Unknown, null, null), (item.State, item.Why, item.Rule));
        Assert.Equal(("mystery", "Origin of " + Folder + "mystery.exe", ""), (item.Name, item.What, item.Back));
        Assert.Equal(3, item.Wakes);
    }

    [Theory]
    [InlineData(Program)]
    [InlineData(Child)]
    public void Programs_with_a_window_or_a_service_in_the_family_are_left_out(int member)
    {
        ProcessEntry[] family = [Running("tool.exe"), StartedBy(Program, "child.exe")];
        Assert.Single(Find(family));

        _withWindow.Add(member);
        Assert.Empty(Find(family));

        _withWindow.Clear();
        _services.Add(member);
        Assert.Empty(Find(family));
    }

    public static TheoryData<string> PathsOfWindows =>
    [
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "part.exe"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles), "microsoft shared", "part.exe"),
        @"C:\Program Files\WindowsApps\Microsoft.SecHealthUI_1000.1.2.0_x64__8wekyb3d8bbwe\part.exe",
    ];

    [Theory]
    [MemberData(nameof(PathsOfWindows))]
    public void Parts_of_windows_are_left_out_unless_they_are_on_the_list(string path)
    {
        _facts.Paths[Program] = path;
        Assert.Empty(Find(Running("part.exe")));
        Assert.Equal(Tool, Assert.Single(Find(Running("tool.exe"))).Rule);
    }

    [Fact]
    public void Store_apps_that_are_not_protected_are_shown()
    {
        _facts.Paths[Program] = @"C:\Program Files\WindowsApps\SpotifyAB.SpotifyMusic_1.2.3.0_x64__zpdnekdrzrea0\Spotify.exe";
        Assert.Equal(RunState.Unknown, Assert.Single(Find(Running("Spotify.exe"))).State);
    }

    [Fact]
    public void Programs_younger_than_a_minute_are_left_out_unless_they_are_on_the_list()
    {
        Assert.Empty(Find(Running("mystery.exe", minutesOld: 0.5)));
        Assert.Single(Find(Running("mystery.exe", minutesOld: 1.1)));
        Assert.Equal(Tool, Assert.Single(Find(Running("tool.exe", minutesOld: 0.5))).Rule);
    }

    [Fact]
    public void The_own_program_never_shows()
    {
        Assert.Empty(Find(StartedBy(Me.Pid, "tool.exe")));

        // Started from another program, all of that one is its family.
        var starter = Running("tool.exe", minutesOld: 80);
        Assert.Empty(FindIn([Explorer, starter, Me with { Parent = Program }, StartedBy(Program, "mystery.exe")]));
    }

    [Fact]
    public void Programs_of_other_users_and_with_more_rights_are_left_out()
    {
        Assert.Empty(Find(Running("tool.exe") with { Session = Me.Session + 1 }));
        _facts.Paths[Program] = null;
        Assert.Empty(Find(Running("tool.exe")));
    }

    [Fact]
    public void Copies_of_one_program_are_one_entry()
    {
        _facts.CommandLines[Child] = _facts.CommandLines[Another] = "python -m mcp";
        _facts.Paths[Another] = (Folder + "python.exe").ToUpperInvariant();
        var items = Find(Running("python.exe"), Running("python.exe", Child), Running("python.exe", Another));
        Assert.Equal(2, items.Count);
        Assert.Equal([Child, Another], items.Single(i => i.Rule == Server).Processes.Select(p => p.Pid).Order());
        Assert.Equal([Program], items.Single(i => i.Rule is null).Processes.Select(p => p.Pid));
    }

    [Fact]
    public void Root_ends_at_the_shell_and_ignores_reused_ids()
    {
        var python = Sample.Process(41, 31, "python.exe", 40);
        var orphan = Sample.Process(91, 71, "adb.exe", 80);
        var table = new ProcessTable(
        [
            Explorer,
            Sample.Process(21, Shell, "claude.exe", 60),
            Sample.Process(31, 21, "cmd.exe", 50),
            python,
            orphan,
            Sample.Process(71, Shell, "new.exe", 5),
        ]);
        Assert.Equal(21, BackgroundPrograms.RootOf(python, table).Pid);
        Assert.Same(orphan, BackgroundPrograms.RootOf(orphan, table));      // its parent's id now belongs to a younger program
        Assert.Same(Explorer, BackgroundPrograms.RootOf(Explorer, table));
    }
}
