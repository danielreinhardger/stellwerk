using System.IO;
using Stellwerk.Common;
using Stellwerk.Core.Apps;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Running;
using Stellwerk.Core.Services;
using Stellwerk.Core.Settings;
using Stellwerk.Details;

namespace Stellwerk.Tests.Details;

/// <summary>What the four kinds of entries tell. The process of these tests serves as a running program.</summary>
public class DetailsTests
{
    static readonly string Nowhere = Path.Combine(Path.GetTempPath(), "StellwerkTest-none");
    static readonly Journal NoHistory = new(Nowhere);
    static readonly UsageLog NoUsage = new(Path.Combine(Nowhere, "usage.json"));
    static readonly ServiceDetails Services = new(NoHistory, NoUsage);

    static IEnumerable<string> Labels(IEnumerable<Fact> facts) => facts.Select(f => f.Label);
    static string TextOf(IEnumerable<Fact> facts, string label) => facts.Single(f => f.Label == label).Text;

    static RunningItem ThisProgram()
    {
        var me = ProcessTable.Read().Me;
        return new() { Id = "app:me", Name = "Tests", State = RunState.Idle, Processes = [me], File = Environment.ProcessPath };
    }

    [Theory]
    [InlineData("Manual", "Only when something asks for it (Manual)")]
    [InlineData("Disabled", "Never (Disabled)")]
    [InlineData("Automatic (delayed)", "With Windows (Automatic (delayed))")]
    [InlineData(null, "Unknown")]
    public void The_start_type_is_explained(string? type, string text) => Assert.Equal(text, ServiceDetails.Starts(type));

    [Fact]
    public void Signs_of_use_become_one_sentence()
    {
        Assert.Equal("While wsl runs", ServiceDetails.CountsAsUsed(new(Processes: ["wsl"])));
        Assert.Equal("While a, b or c runs, or while any program has loaded x.dll or y.dll, or while a VPN is connected",
            ServiceDetails.CountsAsUsed(new(["a", "b", "c"], ["x.dll", "y.dll"], Vpn: true)));
        Assert.Equal("While wsl runs, or while a virtual machine runs", ServiceDetails.CountsAsUsed(new(["wsl"], VirtualMachine: true)));
        Assert.Equal("While this PC shares its internet connection", ServiceDetails.CountsAsUsed(new(Sharing: true)));
        Assert.Equal("Only while it works. Nothing else shows whether someone uses it.", ServiceDetails.CountsAsUsed(new()));
    }

    [Fact]
    public void A_service_tells_its_state_name_and_file()
    {
        var facts = Services.Of("RpcSs");       // runs on every PC
        Assert.Matches(@"^Since .+, for .+\. Process \d+(, shared with \d+ other services?)?\.$", TextOf(facts, "Running"));
        Assert.Equal("With Windows (Automatic)", TextOf(facts, "Starts"));
        Assert.Equal("RpcSs", TextOf(facts, "Service name"));
        Assert.Contains("svchost.exe\nMicrosoft Corporation, version ", TextOf(facts, "File"));
        Assert.DoesNotContain("Used before", Labels(facts));        // only for services whose use can be judged
        Assert.DoesNotContain("Activity", Labels(facts));           // only Home knows that
    }

    [Fact]
    public void Wifi_tells_what_is_lost_and_how_to_get_it_back()
    {
        var facts = Services.OfWifi(new WifiState("Automatic", Syncs: true), hasCable: true);
        Assert.Equal(("Connected", "With Windows (Automatic)"), (TextOf(facts, "Network cable"), TextOf(facts, "Starts")));
        Assert.StartsWith("Wi-Fi, wireless displays and the mobile hotspot.", TextOf(facts, "Without it, you lose"));
        Assert.StartsWith("Undo it under History.", TextOf(facts, "To get it back"));
        Assert.StartsWith("Runs after you sign in", TextOf(facts, "Sync task"));
    }

    /// <summary>Then there is no undo record, so the promise would be wrong.</summary>
    [Fact]
    public void Wifi_that_something_else_turned_off_does_not_promise_an_undo() =>
        Assert.DoesNotContain("To get it back", Labels(Services.OfWifi(WifiState.Off, hasCable: true)));

    [Theory]
    [InlineData(true, false, "Undo it under History.")]
    [InlineData(false, true, "Undo it under History.")]
    [InlineData(false, false, "Select it here to turn it on.")]
    public void Intel_tuning_tells_how_to_get_it_back(bool isOn, bool turnedOffHere, string way)
    {
        var facts = Services.OfTuning(isOn, turnedOffHere);
        Assert.Equal(way, TextOf(facts, "To get it back"));
        Assert.StartsWith(isOn ? "Yes" : "No", TextOf(facts, "Running"));
        Assert.Contains("Innovation Platform Framework", TextOf(facts, "What stays"));
        Assert.Contains("game", TextOf(facts, "Without it, you lose"));
    }

    [Fact]
    public void A_service_from_Home_also_tells_its_use_and_activity()
    {
        var item = ThisProgram() with { Service = "StiSvc" };
        var labels = Labels(new RunningDetails(Services, NoUsage).Of(item)).ToList();
        Assert.Contains("Used before", labels);
        Assert.Contains("Activity", labels);
        Assert.Contains("Service name", labels);
        Assert.DoesNotContain("Command", labels);
    }

    [Fact]
    public void A_program_tells_where_it_comes_from()
    {
        var facts = new RunningDetails(Services, NoUsage).Of(ThisProgram());
        Assert.Equal(["Used before", "Running since", "Started by", "Started in", "Activity", "Process", "File", "Command"], Labels(facts));
        Assert.EndsWith($" {Environment.ProcessId}", TextOf(facts, "Process"));
        Assert.StartsWith(Environment.ProcessPath!, TextOf(facts, "File"));
    }

    [Fact]
    public void Processes_with_the_same_name_are_listed_together()
    {
        var me = ProcessTable.Read().Me;
        var item = ThisProgram() with
        {
            Processes = [me with { Pid = 8, Name = "a.exe" }, me with { Pid = 9, Name = "b.exe" }, me with { Pid = 12, Name = "a.exe" }],
        };
        Assert.Equal("a.exe 8, 12, b.exe 9", RunningDetails.ProcessesOf(item));
    }

    [Fact]
    public void Only_long_commands_are_shortened()
    {
        Assert.Null(RunningDetails.Shortened(null));
        Assert.Equal(new string('x', 400), RunningDetails.Shortened(new string('x', 400)));
        Assert.Equal(new string('x', 400) + "…", RunningDetails.Shortened(new string('x', 401)));
    }

    [Theory]
    [InlineData(@"C:\Tools\", @"C:\Tools\")]
    [InlineData(@"C:\Tools", @"C:\Tools\")]
    [InlineData(@"C:\", null)]
    [InlineData(null, null)]
    public void A_whole_drive_is_not_the_folder_of_a_program(string? folder, string? expected) =>
        Assert.Equal(expected, AppDetails.FolderOf(new("Tool", null, null, folder, 0, null)));

    [Fact]
    public void Running_programs_tell_since_when_and_their_memory()
    {
        Assert.Matches(@"^Since .+, for .+\. .+ [MG]B of memory\.$", AppDetails.Running(file => file == Environment.ProcessPath));
        Assert.Equal("No", AppDetails.Running(_ => false));
    }

    /// <summary>Whether that line is there depends on a setting of this PC.</summary>
    static IEnumerable<Fact> WithoutLastOpened(IEnumerable<Fact> facts) => facts.Where(f => f.Label != "Last opened");

    [Fact]
    public void A_Store_app_tells_what_is_known_and_leaves_out_the_rest()
    {
        var installed = new DateTime(2026, 12, 9, 17, 26, 0);
        var app = new StoreApp("Notes", "Contoso.NoSuchApp_abc", "1.2", Rule: null, Publisher: "", installed, Folder: null);
        Assert.Equal(
            [
                new("Running", "No"), new("Installed", Format.When(installed)), new("Version", "1.2"),
                new("Package", "Contoso.NoSuchApp_abc"),
            ],
            WithoutLastOpened(new AppDetails(NoHistory).OfStoreApp(app)));
    }

    [Fact]
    public void A_desktop_program_adds_what_winget_knows()
    {
        var installed = new DateTime(2026, 12, 9);
        var program = new DesktopProgram("Editor", "Contoso", Icon: null, @"C:\NoSuchFolder\Editor", Bytes: 0, installed);
        var row = new WingetRow("Editor", "Contoso.Editor", "3.1", Available: "", Source: "winget");
        Assert.Equal(
            [
                new("Running", "No"), new("Installed", $"{installed:d}"), new("From", "Contoso"), new("Version", "3.1"),
                new("Folder", @"C:\NoSuchFolder\Editor\"), new("winget name", "Contoso.Editor"),
            ],
            WithoutLastOpened(new AppDetails(NoHistory).OfDesktopProgram(program, row)));
    }

    [Fact]
    public void A_setting_lists_what_is_missing_and_what_is_right()
    {
        const string key = @"HKCU\Software\StellwerkTest-none";
        var rule = new SettingRule("test", "Test", What: "", Group: "", Glyph: "",
            [new(key, "Missing", "dword:1"), new(key, "Gone", null)], Effect: "Sign in again.");
        Assert.Equal([new("Good to know", "Sign in again."), new("Missing", $"not set → 1\n{key}"), new("Already right", "Gone")],
            new SettingDetails(NoHistory).Of(rule));
    }

    [Theory]
    [InlineData("dword:1", "1")]
    [InlineData("text:a:b", "a:b")]
    [InlineData(null, "not set")]
    public void Registry_values_are_shown_without_their_kind(string? data, string text) => Assert.Equal(text, SettingDetails.Plain(data));
}
