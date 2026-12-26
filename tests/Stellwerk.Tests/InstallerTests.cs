using System.Text.RegularExpressions;
using Stellwerk.Core.Running;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests;

/// <summary>What Stellwerk.msi and the app have to agree on.</summary>
public partial class InstallerTests
{
    static readonly string Package = SourceTree.Read("installer/Stellwerk.wxs");

    /// <summary>With another one, Windows would install the next version beside the old one instead of replacing it.</summary>
    [Fact]
    public void Windows_recognises_every_version_as_the_same_program() =>
        Assert.Contains("UpgradeCode=\"710093A1-962E-46F1-A60E-2A051B290D85\"", Package);

    /// <summary>The last page can only start the program by its path.</summary>
    const string OpenWithoutSwitch = "&quot;[App]Stellwerk.exe&quot;";

    [Fact]
    public void The_installer_starts_the_app_with_switches_it_knows() =>
        Assert.Equal([StopRequest.SetupSwitch, Removal.Switch, Removal.AskSwitch, OpenWithoutSwitch],
            ExeCommand().Matches(Package).Select(m => m.Groups[1].Value));

    /// <summary>The offer names a version, and winget has one package for each major version of the runtime.</summary>
    [Fact]
    public void The_app_offers_the_version_of_the_runtime_that_it_needs()
    {
        var version = Regex.Match(SourceTree.Read("src/Stellwerk/Stellwerk.csproj"),
            "Microsoft\\.WindowsAppSDK\\.Runtime\" Version=\"((\\d+)\\.\\d+)");
        var offer = SourceTree.Read("src/Stellwerk/Shell/AppRuntime.cs");
        Assert.Contains($"Windows App Runtime {version.Groups[1].Value} for", offer);
        Assert.Contains($"\"Microsoft.WindowsAppRuntime.{version.Groups[2].Value}\"", offer);
    }

    /// <summary>What the build and the tests bring along must never get the right to change a release.</summary>
    [Fact]
    public void Only_the_last_job_may_write_to_the_repository()
    {
        var (build, draft) = SourceTree.Read(".github/workflows/release.yml").Split("  draft:") is [var a, var b] ? (a, b) : ("", "");
        Assert.DoesNotContain(": write", build);
        Assert.DoesNotContain("github.token", build);
        Assert.Contains("contents: write", draft);
        Assert.DoesNotContain("checkout", draft);
    }

    [Fact]
    public void The_licence_page_shows_the_licence()
    {
        var page = SourceTree.Read("installer/licence.rtf").Replace(@"\u8212?", "—");
        Assert.Contains(Words(SourceTree.Read("LICENSE")), Words(RtfCode().Replace(page, " ")));
    }

    static string Words(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    [GeneratedRegex("ExeCommand=\"([^\"]*)\"")] private static partial Regex ExeCommand();
    [GeneratedRegex(@"\\[a-z]+\d* ?")] private static partial Regex RtfCode();
}
