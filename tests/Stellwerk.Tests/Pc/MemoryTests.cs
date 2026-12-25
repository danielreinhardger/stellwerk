using Stellwerk.Core.Pc;

namespace Stellwerk.Tests.Pc;

public class MemoryTests
{
    const long Gigabyte = 1L << 30;

    [Fact]
    public void Counts_like_task_manager()
    {
        var memory = Memory.Read();
        var installed = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
        Assert.InRange(memory.Total, installed - Gigabyte, installed + Gigabyte);
        Assert.InRange(memory.Used, Gigabyte, memory.Total);
    }
}
