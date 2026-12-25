using Stellwerk.Core.Pc;

namespace Stellwerk.Tests.Support;

/// <summary>Made-up processes. Windows only gives out multiples of 4 as ids, so other numbers never hit a real process.</summary>
static class Sample
{
    public static ProcessEntry Process(int pid, int parent, string name, double minutesOld = 60) =>
        new(pid, parent, name, DateTime.Now.AddMinutes(-minutesOld), CpuMs: 0, Memory: 0, IoBytes: 0, Session: 1);
}
