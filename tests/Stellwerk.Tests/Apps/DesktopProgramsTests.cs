using Stellwerk.Core.Apps;

namespace Stellwerk.Tests.Apps;

public class DesktopProgramsTests
{
    static DesktopProgram Program(string name, string? icon = null) => new(name, null, icon, null, 0, null);

    [Theory]
    [InlineData("App Installer", "Microsoft.DesktopAppInstaller", true)]
    [InlineData("Microsoft Visual C++ 2013 Redistributable (x64)", "x", true)]
    [InlineData("WindowsAppRuntime.1.8", "x", true)]
    [InlineData("Microsoft .NET Runtime 10", "x", true)]
    [InlineData("Wargaming.net Game Center", "Wargaming.GameCenter", false)]
    [InlineData("Blender", "BlenderFoundation.Blender", false)]
    [InlineData("Stellwerk", @"ARP\Machine\X64\{710093A1}", true)]
    public void Shared_parts_and_Stellwerk_itself_are_not_offered_for_removal(string name, string id, bool stays) =>
        Assert.Equal(stays, DesktopPrograms.HasToStay(name, id));

    [Fact]
    public void Shortened_winget_names_still_match()
    {
        var expected = Program("A very long program name 1.0", icon: "i");
        var programs = new DesktopPrograms([expected, Program("Other")]);
        Assert.Same(expected, programs.Match("A very long prog…"));
        Assert.Null(programs.Match("A very"));
    }

    [Fact]
    public void The_entry_with_an_icon_is_preferred()
    {
        var expected = Program("app", icon: "i");
        Assert.Same(expected, new DesktopPrograms([Program("App"), expected]).Match("APP"));
    }
}
