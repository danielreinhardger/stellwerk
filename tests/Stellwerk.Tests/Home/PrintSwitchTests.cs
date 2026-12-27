using Stellwerk.Core.Pc;
using Stellwerk.Home;

namespace Stellwerk.Tests.Home;

public class PrintSwitchTests
{
    [Theory]
    [InlineData(false, StartType.Manual, "Programs find no printer now, and no Print to PDF. Turn it on before you print.")]
    [InlineData(false, StartType.Disabled, "Programs find no printer now, and no Print to PDF. Turn it on before you print.")]
    [InlineData(true, StartType.Manual, "Until you turn it off or restart Windows.")]
    [InlineData(true, StartType.Automatic, "Starts with Windows. Once you turn it off, it only runs when you turn it on here.")]
    [InlineData(false, null, "This Windows cannot print.")]
    public void Says_how_long_it_stays_that_way(bool isOn, string? startType, string text) =>
        Assert.Equal(text, PrintSwitch.Describe(isOn, startType));
}
