using Stellwerk.Core;
using Stellwerk.Core.Apps;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Privacy;
using Stellwerk.Core.Running;
using Stellwerk.Core.Services;
using Stellwerk.Core.Settings;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Changes;

/// <summary>
/// Undo records, the installer and the scheduled tasks of every older version rely on what is written here. If one of these tests
/// fails, change the program and not the test.
/// </summary>
public class JournalFormatTests : TemporaryFolder
{
    /// <summary>One step per kind of change, exactly as the first version wrote it.</summary>
    static readonly Dictionary<string, string> OldSteps = new()
    {
        ["service"] = """
                {
                  "Op": "service",
                  "Target": "StiSvc",
                  "Label": "StiSvc: Automatic \u2192 Manual",
                  "Before": "Automatic",
                  "After": "Manual",
                  "Status": "Done",
                  "Message": null,
                  "Data": {
                    "running": "True"
                  }
                }
            """,
        ["setting"] = $$"""
                {
                  "Op": "setting",
                  "Target": "edge-background",
                  "Label": "Edge runs only while it is open",
                  "Before": "[{{OldEdgeValue("StartupBoostEnabled", "null")}},{{OldEdgeValue("BackgroundModeEnabled", "null")}}]",
                  "After": "[{{OldEdgeValue("StartupBoostEnabled", Zero)}},{{OldEdgeValue("BackgroundModeEnabled", Zero)}}]",
                  "Status": "Undone",
                  "Message": null,
                  "Data": {
                    "user": "S-1-5-21-1-2-3-1001",
                    "newKeys": "[\u0022HKLM\\\\Software\\\\Policies\\\\Microsoft\\\\Edge\u0022]"
                  }
                }
            """,
        ["appx"] = """
                {
                  "Op": "appx",
                  "Target": "MicrosoftWindows.CrossDevice_cw5n1h2txyewy",
                  "Label": "Uninstall Cross Device Experience Host",
                  "Before": "0.26102.73.0",
                  "After": "",
                  "Status": "Done",
                  "Message": null,
                  "Data": {
                    "storeId": "9NTXGKQ8P7N0"
                  }
                }
            """,
        ["winget"] = """
                {
                  "Op": "winget",
                  "Target": "BlenderFoundation.Blender",
                  "Label": "Blender: 5.3.0 \u2192 5.3.1",
                  "Before": "5.3.0",
                  "After": "5.3.1",
                  "Status": "Failed",
                  "Message": "Another installation is running. Try again when it has finished. (0x8A150102)",
                  "Data": {}
                }
            """,
        ["autostop"] = """
                {
                  "Op": "autostop",
                  "Target": "idle services",
                  "Label": "Automatic stopping: off \u2192 on",
                  "Before": "off",
                  "After": "on",
                  "Status": "Pending",
                  "Message": null,
                  "Data": {}
                }
            """,
        ["afterstart"] = """
                {
                  "Op": "afterstart",
                  "Target": "after start",
                  "Label": "Closing after each start: off \u2192 on",
                  "Before": "off",
                  "After": "on",
                  "Status": "Done",
                  "Message": null,
                  "Data": {
                    "user": "S-1-5-21-1-2-3-1001"
                  }
                }
            """,
        ["noid"] = """
                {
                  "Op": "noid",
                  "Target": "Privacy,DNS",
                  "Label": "noid-privacy: Privacy, DNS",
                  "Before": null,
                  "After": "apply",
                  "Status": "Done",
                  "Message": "Restart Windows to finish.",
                  "Data": {
                    "zip": "C:\\ProgramData\\Stellwerk\\cache\\NoIDPrivacy-v2.2.4.zip",
                    "sha": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
                    "tag": "v2.2.4",
                    "dns": "Quad9",
                    "privacy": "MSRecommended",
                    "session": "C:\\Program Files\\Stellwerk\\noid-privacy\\v2.2.4\\Backups\\Session_20261225_083140"
                  }
                }
            """,
    };

    const string Zero = @"\u0022dword:0\u0022";

    /// <summary>JSON inside JSON, so every quotation mark is written as \u0022.</summary>
    static string OldEdgeValue(string name, string data) =>
        @"{\u0022Key\u0022:\u0022HKLM\\\\Software\\\\Policies\\\\Microsoft\\\\Edge\u0022,"
        + @"\u0022Name\u0022:\u0022" + name + @"\u0022,\u0022Data\u0022:" + data + "}";

    static readonly DateTime Time = new DateTime(2026, 12, 25, 8, 31, 40, DateTimeKind.Local).AddTicks(3682853);

    /// <summary>A whole file. Times are written with the time zone of the PC, so they cannot be fixed text.</summary>
    static string OldRecord(string step, string undone = "null") => $$"""
        {
          "Id": "20261225-083140-3a9d9b",
          "Time": "{{Time:O}}",
          "Area": "Services",
          "Title": "Old record",
          "Undone": {{undone}},
          "Journaled": true,
          "Items": [
        {{step}}
          ]
        }
        """.ReplaceLineEndings("\r\n");

    public static TheoryData<string> OldNames => [.. OldSteps.Keys];

    ChangeSet ReadOld(string text)
    {
        Write("20261225-083140-3a9d9b.json", text);
        return Assert.Single(new Journal(Folder).Read().Sets);
    }

    ChangeItem OldItem(string name) => Assert.Single(ReadOld(OldRecord(OldSteps[name])).Items);

    [Theory]
    [MemberData(nameof(OldNames))]
    public void Old_records_are_written_back_unchanged(string name)
    {
        foreach (var undone in new[] { "null", $"\"{Time.AddMinutes(5):O}\"" })
        {
            var text = OldRecord(OldSteps[name], undone);
            new Journal(Folder).Save(ReadOld(text));
            Assert.Equal(text, File.ReadAllText(Assert.Single(Directory.GetFiles(Folder))));
        }
    }

    [Theory]
    [MemberData(nameof(OldNames))]
    public void Old_records_find_their_operation(string name) =>
        Assert.Equal(name, new StepRunner(Operations.All).OperationOf(OldItem(name)).Name);

    [Fact]
    public void Old_records_are_read_completely()
    {
        var set = ReadOld(OldRecord(OldSteps["service"], undone: $"\"{Time.AddMinutes(5):O}\""));
        Assert.Equal(("20261225-083140-3a9d9b", "Services", "Old record"), (set.Id, set.Area, set.Title));
        Assert.Equal((Time, Time.AddMinutes(5), true), (set.Time, set.Undone, set.Journaled));

        var item = Assert.Single(set.Items);
        Assert.Equal(("service", "StiSvc", "StiSvc: Automatic → Manual"), (item.Op, item.Target, item.Label));
        Assert.Equal(("Automatic", "Manual", ItemStatus.Done), (item.Before, item.After, item.Status));
        Assert.Null(item.Message);
        Assert.Equal("True", Assert.Single(item.Data, d => d.Key == "running").Value);
    }

    [Fact]
    public void Names_of_operations_stay() =>
        Assert.Equal(
            ["afterstart", "appx", "autostop", "noid", "service", "setting", "stopservice", "winget"],
            Operations.All.Select(o => o.Name).Order(StringComparer.Ordinal));

    /// <summary>What the pages plan today has to be what they planned then, or old and new records would not meet.</summary>
    [Theory]
    [MemberData(nameof(OldNames))]
    public void New_plans_look_like_old_ones(string name)
    {
        var (old, plan) = (OldItem(name), Plan(name));
        Assert.Equal((old.Op, old.Target, old.After), (plan.Op, plan.Target, plan.After));
        if (name != "service") Assert.Equal(old.Label, plan.Label);     // that one names the present start type
        Assert.Equal((null, ItemStatus.Pending, null), (plan.Before, plan.Status, plan.Message));

        // The rest of the data is only known once the step has been prepared or done.
        string[] later = ["running", "user", "newKeys", "session"];
        string[] nowInTheSource = ["sha", "tag"];       // so that no plan can name another release
        Assert.Equal(old.Data.Where(d => !later.Concat(nowInTheSource).Contains(d.Key)), plan.Data.Where(d => !later.Contains(d.Key)));
    }

    static ChangeItem Plan(string name) => name switch
    {
        "service" => ServiceOperation.Plan("StiSvc", StartType.Manual),
        "setting" => SettingOperation.Plan(SettingCatalog.Rules.Single(r => r.Id == "edge-background")),
        "appx" => StoreAppOperation.PlanRemoval(CrossDevice),
        "winget" => WingetOperation.PlanUpdate(new("Blender", "BlenderFoundation.Blender", "5.3.0", "5.3.1", "winget")),
        "autostop" => AutoStopOperation.Plan(on: true),
        "afterstart" => AfterStartOperation.Plan(on: true),
        "noid" => NoidOperation.Plan(NoidMode.Apply, new(["Privacy", "DNS"], "Quad9", "MSRecommended"),
            @"C:\ProgramData\Stellwerk\cache\NoIDPrivacy-v2.2.4.zip"),
        _ => throw new ArgumentException($"No plan for {name}"),
    };

    static StoreApp CrossDevice => new("Cross Device Experience Host", "MicrosoftWindows.CrossDevice_cw5n1h2txyewy", "0.26102.73.0",
        AppCatalog.RuleFor("MicrosoftWindows.CrossDevice"), Publisher: null, Installed: null, Folder: null);

    /// <summary>Preparing only reads, so this is safe for every kind that does not ask winget.</summary>
    [Theory]
    [InlineData("service", "RpcSs")]        // exists on every PC
    [InlineData("setting", "edge-background")]
    public void Prepared_steps_carry_the_same_data_as_old_ones(string name, string target)
    {
        var item = Plan(name);
        item.Target = target;
        new StepRunner(Operations.All).OperationOf(item).Prepare([item]);
        Assert.NotNull(item.Before);
        Assert.Empty(OldItem(name).Data.Keys.Except(item.Data.Keys));
    }

    [Fact]
    public void Values_of_a_setting_are_written_as_before()
    {
        const string present = """{"Key":"HKCU\\Software\\A","Name":"N","Data":"dword:1"}""";
        const string missing = """{"Key":"HKLM\\Software\\B","Name":"M","Data":null}""";
        List<RegistryItem> values = [new(@"HKCU\Software\A", "N", "dword:1"), new(@"HKLM\Software\B", "M", null)];
        Assert.Equal($"[{present},{missing}]", SettingOperation.Write(values));
    }

    [Fact]
    public void No_setting_has_left_the_list()
    {
        string[] released = ["search-web", "tips", "edge-ads", "edge-background", "explorer-preload", "no-auto-restart", "end-task"];
        Assert.Empty(released.Except(SettingCatalog.Rules.Select(r => r.Id)));
    }

    [Fact]
    public void Ids_in_the_usage_notes_stay()
    {
        var server = new ProgramRule("python", "", "", "", CommandLine: "mcp");
        Assert.Equal("svc:StiSvc", RunningItem.IdOfService("StiSvc"));
        Assert.Equal(@"app:c:\tools\python.exemcp", RunningItem.IdOfProgram(@"C:\Tools\Python.exe", server));
        Assert.Equal(@"app:c:\tools\python.exe", RunningItem.IdOfProgram(@"C:\Tools\Python.exe", null));
    }

    [Fact]
    public void Switches_for_the_installer_and_the_tasks_stay() =>
        Assert.Equal(("--setup", "--stop-now", "--stop-idle", "--after-start"),
            (StopRequest.SetupSwitch, StopRequest.Switch, AutoStop.Switch, AfterStart.Switch));

    /// <summary>Install.ps1 removes the tasks by name.</summary>
    [Theory]
    [InlineData("AfterStart.cs", "Stellwerk - close after start")]
    [InlineData("AutoStop.cs", "Stellwerk - stop idle services")]
    [InlineData("StopRequest.cs", "Stellwerk - stop on request")]
    public void Names_of_the_scheduled_tasks_stay(string file, string task)
    {
        Assert.Contains($"new(\"{task}\"", SourceTree.Read($"src/Stellwerk.Core/Running/{file}"));
        Assert.Contains($"'{task}'", SourceTree.Read("Install.ps1"));
    }

    /// <summary>Without the runtime the app only shows a message, and nobody sees it during the installation.</summary>
    [Fact]
    public void The_installer_asks_for_the_runtime_that_the_app_needs()
    {
        var version = Environment.Version.Major;
        Assert.Contains($"<TargetFramework>net{version}.0-", SourceTree.Read("Directory.Build.props"));
        Assert.Contains($@"Microsoft.WindowsDesktop.App\{version}.*", SourceTree.Read("Install.ps1"));
        Assert.Contains($"Microsoft.DotNet.DesktopRuntime.{version}", SourceTree.Read("Install.ps1"));
        Assert.Contains($"Microsoft.DotNet.DesktopRuntime.{version}", SourceTree.Read("README.md"));
    }
}
