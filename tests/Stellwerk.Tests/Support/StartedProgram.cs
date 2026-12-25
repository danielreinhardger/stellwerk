using System.Diagnostics;
using Stellwerk.Core.Pc;

namespace Stellwerk.Tests.Support;

/// <summary>A program that the test itself starts, and that ends with the test at the latest.</summary>
sealed class StartedProgram : IDisposable
{
    static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    StartedProgram(ProcessStartInfo setup)
    {
        setup.CreateNoWindow = true;
        setup.UseShellExecute = false;
        Process = Process.Start(setup)!;
    }

    public Process Process { get; }

    /// <summary>Something small that runs for a minute and uses the network DLLs.</summary>
    public static StartedProgram Ping(Environment.SpecialFolder folder = Environment.SpecialFolder.System) =>
        new(new(Path.Combine(Environment.GetFolderPath(folder), "ping.exe"), "-n 60 127.0.0.1"));

    /// <summary>Windows PowerShell that waits for commands.</summary>
    public static StartedProgram PowerShell() =>
        new(new("powershell.exe", "-NoProfile -Command -") { RedirectStandardInput = true, RedirectStandardOutput = true });

    /// <summary>Runs a command in PowerShell and waits until it is done.</summary>
    public void Do(string command)
    {
        const string done = "done";
        Process.StandardInput.WriteLine($"{command}; '{done}'");
        Assert.Equal(done, Process.StandardOutput.ReadLine());
    }

    public ProcessEntry Entry => ProcessTable.Read().Find(Process.Id)!;

    /// <summary>A program is in the process list before it has loaded all its DLLs, so some things take a moment.</summary>
    public static bool Soon(Func<bool> isTrue) => SpinWait.SpinUntil(() =>
    {
        if (isTrue()) return true;
        Thread.Sleep(50);
        return false;
    }, Patience);

    public void Dispose()
    {
        if (!Process.HasExited) Process.Kill();
        Process.WaitForExit();
        Process.Dispose();
    }
}
