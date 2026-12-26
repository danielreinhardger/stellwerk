using System.Runtime.InteropServices;
using Stellwerk.Core.Pc;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Pc;

/// <summary>These calls find their function by its position, so this compares them with what scripts get for the same file.</summary>
public class ShortcutTests : TemporaryFolder
{
    static readonly dynamic Shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;

    static (string Icon, string Target) AsScriptsSee(string link)
    {
        var shortcut = Shell.CreateShortcut(link);
        return (shortcut.IconLocation, shortcut.TargetPath);
    }

    string Make(string name, string target, string? icon = null)
    {
        var shortcut = Shell.CreateShortcut(In(name + ".lnk"));
        shortcut.TargetPath = target;
        if (icon is not null) shortcut.IconLocation = icon;
        shortcut.Save();
        return In(name + ".lnk");
    }

    static string Notepad => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "notepad.exe");

    [Fact]
    public void Tells_target_and_icon()
    {
        var plain = Shortcut.Read(Make("plain", Notepad));
        Assert.Equal(",0", plain.Icon);
        Assert.Equal(Notepad, plain.Target, ignoreCase: true);
        Assert.Equal(@"C:\a, b\Ä.ico,-12", Shortcut.Read(Make("Grün", Notepad, @"C:\a, b\Ä.ico,-12")).Icon);
        Assert.Equal(",3", Shortcut.Read(Make("only a number", Notepad, ",3")).Icon);
    }

    [Fact]
    public void Its_name_can_have_characters_that_scripts_cannot_open()
    {
        File.Move(Make("a", Notepad), In("☃.lnk"));
        Assert.Equal(Notepad, Shortcut.Read(In("☃.lnk")).Target, ignoreCase: true);
    }

    [Theory]
    [InlineData(@"%windir%\System32\cmd.exe", @"%SystemRoot%\System32\shell32.dll,5")]
    [InlineData(@"C:\Gone\away.exe", null)]
    [InlineData(@"C:\Windows", null)]
    public void Says_the_same_as_for_scripts(string target, string? icon)
    {
        var link = Make("a", target, icon);
        Assert.Equal(AsScriptsSee(link), Shortcut.Read(link));
    }

    [Fact]
    public void A_missing_or_damaged_one_is_empty()
    {
        Assert.Equal((",0", ""), Shortcut.Read(In("missing.lnk")));
        Assert.Equal((",0", ""), Shortcut.Read(In("no folder", "missing.lnk")));
        Assert.Equal((",0", ""), Shortcut.Read(Write("damaged.lnk", "no shortcut")));
        Assert.Equal((",0", ""), Shortcut.Read(Write("empty.lnk", "")));
    }

    [Fact]
    public void Every_shortcut_in_the_start_menu_is_read_as_scripts_see_it()
    {
        var everywhere = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        var links = new[] { Environment.SpecialFolder.CommonPrograms, Environment.SpecialFolder.Programs }
            .SelectMany(menu => Directory.EnumerateFiles(Environment.GetFolderPath(menu), "*.lnk", everywhere))
            .Where(link => link.All(c => c < 256));     // scripts cannot open the others
        foreach (var link in links) Assert.Equal((link, AsScriptsSee(link)), (link, Shortcut.Read(link)));
    }

    /// <summary>The app reads them in the background, and .NET does not start COM for every kind of thread.</summary>
    [Theory]
    [InlineData(ApartmentState.STA)]
    [InlineData(ApartmentState.MTA)]
    public void Works_on_any_thread(ApartmentState kind)
    {
        var link = Make("a", Notepad);
        (string, string Target) read = default;
        var thread = new Thread(() => read = Shortcut.Read(link));
        thread.SetApartmentState(kind);
        thread.Start();
        thread.Join();
        Assert.Equal(Notepad, read.Target, ignoreCase: true);
    }
}
