using Stellwerk.Core.Pc;
using Stellwerk.Core.Running;
using Stellwerk.Core.Services;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Running;

public class ServiceUsersTests
{
    static User? UserOf(IdleRule rule, int servicePid = 0) => ServiceUsers.Of(new("s", rule, servicePid));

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
