using System.Diagnostics;
using Stellwerk.Core.Pc;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Pc;

public class LocalPathTests : TemporaryFolder
{
    /// <summary>Opening one of them with administrator rights would sign in on the other PC with that account.</summary>
    [Theory]
    [InlineData(@"\\server\share\plan.json")]
    [InlineData("//server/share/plan.json")]
    [InlineData(@"\\?\UNC\server\share\plan.json")]
    [InlineData(@"\\.\pipe\plan")]
    public void Files_on_other_PCs_are_refused(string path) => Assert.Throws<InvalidOperationException>(() => LocalPath.Require(path));

    /// <summary>Such a link can only lead to a folder of this PC, and some people keep their profile behind one.</summary>
    [Fact]
    public void Links_to_other_folders_of_this_PC_are_fine()
    {
        Directory.CreateDirectory(In("real"));
        using (var link = Process.Start(new ProcessStartInfo("cmd.exe", ["/d", "/c", "mklink", "/J", In("link"), In("real")])
        {
            CreateNoWindow = true,
        })!) link.WaitForExit();
        Assert.True(LocalPath.IsLink(In("link")));
        Assert.Equal(In("link", "x.zip"), LocalPath.Require(In("link", "x.zip")));
        Assert.True(LocalPath.HasLinkBelow(Folder, In("link", "a", "b")));
        Assert.False(LocalPath.HasLinkBelow(Folder, In("real", "a", "b")));
        Assert.False(LocalPath.HasLinkBelow(In("link"), In("link", "a")));      // only what is below counts
        Directory.Delete(In("link"));
    }

    /// <summary>Windows only lets administrators and developers make these, so this test is skipped for everyone else.</summary>
    [Fact]
    public void Links_to_other_PCs_are_refused()
    {
        try { File.CreateSymbolicLink(In("plan.json"), @"\\server.invalid\share\plan.json"); }
        catch (IOException) { return; }
        Assert.Throws<InvalidOperationException>(() => LocalPath.Require(In("plan.json")));
        File.Delete(In("plan.json"));
    }

    /// <summary>Another user can start a program from there and wait until someone wants to know its name.</summary>
    [Fact]
    public void Programs_on_other_PCs_are_not_opened_for_their_name() =>
        Assert.Equal("wsl", ProgramFile.NameOf(@"\\server.invalid\share\wsl.exe"));

    [Fact]
    public void Files_of_this_PC_get_their_full_path()
    {
        var folder = Environment.SystemDirectory;
        Assert.Equal(Path.Combine(folder, "x.zip"), LocalPath.Require(Path.Combine(folder, @"y\..\x.zip")));
    }
}
