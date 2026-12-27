using Stellwerk.Core.Apps;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Apps;

public class OneDriveTests : TemporaryFolder
{
    /// <summary>OneDrive can take over these folders. Without it, some of the files in them might only be online.</summary>
    [Theory]
    [InlineData(@"C:\Users\me\OneDrive\Desktop", true)]
    [InlineData(@"c:\users\ME\onedrive\Dokumente\", true)]
    [InlineData(@"D:\Work - Contoso\Documents", true)]
    [InlineData(@"C:\Users\me\Desktop", false)]
    [InlineData(@"C:\Users\me\OneDriveBackup\Desktop", false)]
    [InlineData("", false)]
    public void Notices_folders_inside_a_synced_one(string folder, bool isInside)
    {
        string[] synced = [@"C:\Users\me\OneDrive", @"D:\Work - Contoso\"];
        Assert.Equal(isInside ? [Path.GetFileName(folder.TrimEnd('\\'))] : [], OneDrive.Inside(synced, [folder]));
    }

    [Fact]
    public void Without_an_account_nothing_is_inside() => Assert.Empty(OneDrive.Inside([], [@"C:\Users\me\Desktop"]));

    [Fact]
    public void Its_folder_only_goes_when_there_is_nothing_in_it()
    {
        Write(@"empty\desktop.ini", "");
        File.SetAttributes(In("empty"), FileAttributes.Directory | FileAttributes.ReadOnly);       // as Windows does with this one
        Write(@"used\desktop.ini", "");
        Write(@"used\letter.txt", "");
        Directory.CreateDirectory(In(@"nested\Documents"));
        foreach (var name in new[] { "empty", "used", "nested", "none" }) OneDrive.RemoveIfEmpty(In(name));
        Assert.Equal(["nested", "used"], Directory.GetDirectories(Folder).Select(Path.GetFileName).Order());
        Assert.Equal(2, Directory.GetFiles(In("used")).Length);
    }

    [Fact]
    public void What_is_still_in_use_stays()
    {
        Write(@"program\setup\old.log", "");
        using (new FileStream(Write(@"program\1.0\shell.dll", ""), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            OneDrive.RemoveWhatIsFree(In("program"));
            Assert.Equal([In("program", "1.0", "shell.dll")], Directory.GetFiles(In("program"), "*", SearchOption.AllDirectories));
            Assert.False(Directory.Exists(In("program", "setup")));
        }
        OneDrive.RemoveWhatIsFree(In("program"));
        Assert.False(Directory.Exists(In("program")));
    }

    [Fact]
    public void It_is_on_the_list_of_apps_that_many_do_not_need()
    {
        var rule = AppCatalog.RuleFor(OneDrive.WingetId)!;
        Assert.Equal(("Microsoft OneDrive", false), (rule.Program, rule.Recommended));       // whoever uses it would miss it
    }
}
