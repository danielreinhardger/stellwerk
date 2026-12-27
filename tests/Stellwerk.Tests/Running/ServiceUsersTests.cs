using Stellwerk.Core.Pc;
using Stellwerk.Core.Running;
using Stellwerk.Core.Services;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Running;

public class ServiceUsersTests
{
    static User? UserOf(IdleRule rule, int servicePid = 0) =>
        new ServiceUsers([rule]).Find([new("s", rule, servicePid)], ProcessTable.Read())["s"];

    [Fact]
    public void Sees_programs_and_loaded_client_dlls()
    {
        using var ping = StartedProgram.Ping(Environment.SpecialFolder.SystemX86);
        Assert.NotNull(UserOf(new(Processes: ["PING"])));
        Assert.Null(UserOf(new(Processes: ["PING"]), ping.Process.Id));     // the service's own process does not count
        Assert.True(StartedProgram.Soon(() => UserOf(new(Modules: ["IPHLPAPI.DLL"])) is not null));
        Assert.Null(UserOf(new(Processes: ["no-such-program"], Modules: ["no-such.dll"])));
    }

    [Fact]
    public void One_pass_answers_for_every_service()
    {
        using var ping = StartedProgram.Ping();
        WatchedService[] services = [new("Used", new(Processes: ["ping"]), 0), new("Unused", new(Processes: ["no-such-program"]), 0)];
        var users = new ServiceUsers(services.Select(s => s.Rule)).Find(services, ProcessTable.Read());
        Assert.Equal(ping.Process.MainModule!.FileName, users["used"]?.Path, ignoreCase: true);
        Assert.Null(users["Unused"]);
    }

    [Fact]
    public void Virtual_machine_counts_although_the_service_started_its_worker()
    {
        const int service = 11;
        var host = Sample.Process(service, 0, "vmcompute.exe");
        var worker = Sample.Process(21, service, "vmwp.exe", minutesOld: 5);
        var rule = new IdleRule(VirtualMachine: true);
        User? With(params ProcessEntry[] running) => new ServiceUsers([rule]).Find([new("vm", rule, service)], new(running))["vm"];

        Assert.Equal("a running virtual machine", With(host, worker)?.Name);
        Assert.Null(With(host));
    }

    [Fact]
    public void A_shared_connection_is_recognised_by_the_address_of_this_PC()
    {
        Assert.True(ServiceUsers.Pass.HasAddress("127.0.0.1"));
        Assert.False(ServiceUsers.Pass.HasAddress("192.0.2.1"));        // only for examples, so nobody has it
    }

    /// <summary>Right before stopping a service, "cannot be seen" must not count as "does not use it".</summary>
    [Fact]
    public void A_program_that_hides_what_it_uses_counts_as_a_user()
    {
        const int service = 11;
        var game = Sample.Process(21, 1, "game.exe");
        var rule = new IdleRule(Modules: ["GameInput.dll"]);
        string? Hidden(ProcessEntry program, string? path, params string[]? modules) =>
            new ServiceUsers.Pass(new([program]), _ => modules?.ToHashSet(), _ => path).HiddenFrom(new("s", rule, service))?.Program;

        Assert.Equal("game", Hidden(game, @"D:\Games\game.exe", modules: null));
        Assert.Null(Hidden(game, @"D:\Games\game.exe", modules: []));       // it lets itself be looked at
        Assert.Null(Hidden(game, Path.Combine(Environment.SystemDirectory, "winlogon.exe"), modules: null));
        Assert.Null(Hidden(game, path: null, modules: null));               // has just ended
        var shared = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        Assert.Null(Hidden(game, Path.Combine(shared, @"Microsoft\Windows Defender\Platform\4.18\helper.exe"), modules: null));
        Assert.Equal("game", Hidden(game, Path.Combine(shared, @"Games\game.exe"), modules: null));
        Assert.Null(Hidden(game with { Session = 0 }, @"D:\Games\game.exe", modules: null));
        Assert.Null(Hidden(game with { Parent = service, Pid = service }, @"D:\Games\game.exe", modules: null));
    }

    [Fact]
    public void Whoever_asks_with_the_rights_of_Windows_gets_the_plain_name()
    {
        using var ping = StartedProgram.Ping();
        Assert.Equal("ping", ServiceUsers.NameOf(new("s", new(Processes: ["PING"]), 0)), ignoreCase: true);
        Assert.Null(ServiceUsers.NameOf(new("s", new(Processes: ["no-such-program"]), 0)));
    }

    /// <summary>Small parts of Windows that hardly any program loads.</summary>
    static readonly (string Object, string Dll)[] Rare =
    [
        ("Scripting.Dictionary", "scrrun.dll"),
        ("WScript.Network", "wshom.ocx"),
        ("IMAPI2.MsftDiscMaster2", "imapi2.dll"),
        ("WbemScripting.SWbemLocator", "wbemdisp.dll"),
        ("CDO.Message", "cdosys.dll"),
    ];

    [Fact]
    public void Remembered_programs_are_still_noticed_when_they_load_the_dll_later()
    {
        // One that no other program has loaded right now. An open Stellwerk has some of them.
        var (com, dll) = Rare.First(r => UserOf(new(Modules: [r.Dll])) is null);
        var service = new WatchedService("s", new(Modules: [dll]), 0);
        var users = new ServiceUsers([service.Rule]);
        User? Now() => users.Find([service], ProcessTable.Read())["s"];

        using (var program = StartedProgram.PowerShell())
        {
            program.Do("$x = 1");
            Assert.Null(Now());         // looked at and remembered without it
            program.Do($"$x = New-Object -ComObject {com}");
            Assert.Contains("PowerShell", Now()?.Name);
        }
        Assert.Null(Now());
    }
}
