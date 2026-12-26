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

    [Fact]
    public void The_installer_starts_the_app_with_switches_it_knows() =>
        Assert.Equal([StopRequest.SetupSwitch, Removal.Switch, Removal.AskSwitch, ""],
            ExeCommand().Matches(Package).Select(m => m.Groups[1].Value));

    /// <summary>Without .NET the app could only show a message, and during the installation nobody would see that.</summary>
    [Fact]
    public void The_installer_asks_for_the_version_of_NET_that_the_app_needs()
    {
        var version = Environment.Version.Major;
        Assert.Contains($"<TargetFramework>net{version}.0-windows</TargetFramework>", SourceTree.Read("Directory.Build.props"));
        Assert.Contains($"MinVersion=\"{version}.0.0.0\" MaxVersion=\"{version}.65535.65535.65535\"", Package);
        Assert.Contains($"Microsoft.DotNet.DesktopRuntime.{version} ", SourceTree.Read("installer/DotNet.wxs"));
    }

    /// <summary>With only a name, Windows would first look in the folder of the download, where anything can lie.</summary>
    [Fact]
    public void Programs_are_started_with_their_full_path()
    {
        var command = SourceTree.Read("installer/DotNet.wxs");
        Assert.Contains(@"&quot;[LocalAppDataFolder]Microsoft\WindowsApps\winget.exe&quot; install", command);
        Assert.Contains("&quot;[System64Folder]msiexec.exe&quot; /i", command);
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
