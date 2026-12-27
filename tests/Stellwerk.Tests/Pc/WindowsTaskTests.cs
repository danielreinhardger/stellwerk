using Stellwerk.Core.Pc;

namespace Stellwerk.Tests.Pc;

public class WindowsTaskTests
{
    [Theory]
    [InlineData(@"\Microsoft\Windows\WlanSvc\NoSuchTask")]
    [InlineData(@"\Microsoft\Windows\NoSuchFolder\NoSuchTask")]
    public void A_task_this_Windows_does_not_have_is_neither_on_nor_off(string path) => Assert.Null(new WindowsTask(path).IsEnabled);

    [Fact]
    public void A_task_in_a_folder_is_found() =>
        Assert.NotNull(new WindowsTask(@"\Microsoft\Windows\Multimedia\SystemSoundsService").IsEnabled);
}
