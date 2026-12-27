using Stellwerk.Core.Pc;

namespace Stellwerk.Tests.Pc;

/// <summary>What programs with administrator rights get to see.</summary>
public class CleanEnvironmentTests
{
    static readonly string Windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

    [Fact]
    public void Nothing_of_the_user_gets_through()
    {
        const string planted = "COR_PROFILER_PATH";
        Environment.SetEnvironmentVariable(planted, @"C:\Users\Public\x.dll");
        try
        {
            var variables = CleanEnvironment.Variables();
            Assert.False(variables.ContainsKey(planted));
            Assert.False(variables.ContainsKey("PSModulePath"));
        }
        finally { Environment.SetEnvironmentVariable(planted, null); }
    }

    /// <summary>
    /// The helper forgets all variables first, and then Windows has no answer for this folder. noid-privacy got "" for it and stopped
    /// halfway. A test cannot forget its variables, so this makes sure that nobody asks Windows.
    /// </summary>
    [Fact]
    public void The_folder_for_all_users_is_known_without_any_variable()
    {
        Assert.Equal(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), CleanEnvironment.ProgramData);
        Assert.DoesNotContain(CleanEnvironment.Variables(), variable => variable.Value == "");
        Assert.DoesNotContain(Support.SourceTree.Lines("src", ".cs"), line => line.Text.Contains("SpecialFolder.CommonApplicationData"));
    }

    /// <summary>noid-privacy writes files there and then imports them with administrator rights.</summary>
    [Fact]
    public void Temporary_files_are_out_of_reach_for_other_programs()
    {
        var variables = CleanEnvironment.Variables();
        Assert.Equal((Path.Combine(Windows, "SystemTemp"), variables["TEMP"]), (variables["TEMP"], variables["TMP"]));
        Assert.True(Directory.Exists(variables["TEMP"]));
        if (Account.IsAdmin) return;
        Assert.Throws<UnauthorizedAccessException>(() => File.WriteAllText(Path.Combine(variables["TEMP"], "stellwerk-test"), ""));
    }

    [Fact]
    public void Programs_are_only_found_in_the_folders_of_Windows()
    {
        var folders = CleanEnvironment.Variables()["Path"].Split(';');
        Assert.All(folders, folder => Assert.StartsWith(Windows, folder, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Windows_PowerShell_still_works_with_it()
    {
        var program = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
        const string command = "(Get-ItemProperty 'HKLM:\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion').CurrentBuildNumber; "
            + "Join-Path $env:ProgramData x; $env:USERPROFILE; (ConvertFrom-Json '{\"a\":5}').a; & cmd.exe /d /c exit 7; $LASTEXITCODE";
        var result = CommandLineTool.Run(program, ["-NoProfile", "-Command", command], environment: CleanEnvironment.Variables());
        Assert.Equal(
            [
                Environment.OSVersion.Version.Build.ToString(),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "x"),
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "5", "7",
            ],
            result.Output.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries));
    }

    [Theory]
    [InlineData("CORECLR_ENABLE_PROFILING", true)]
    [InlineData("cor_profiler_path", true)]
    [InlineData("DOTNET_STARTUP_HOOKS", true)]
    [InlineData("DOTNET_ADDITIONAL_DEPS", true)]
    [InlineData("DOTNET_GCName", true)]
    [InlineData("DOTNET_SYSTEM_GLOBALIZATION_APPLOCALICU", true)]
    [InlineData("DOTNET_SYSTEM_GLOBALIZATION_INVARIANT", false)]
    [InlineData("DOTNET_ROOT", false)]       // Stellwerk does not look there
    [InlineData("DOTNET_CLI_TELEMETRY_OPTOUT", false)]
    [InlineData("Path", false)]
    public void Variables_that_make_NET_load_a_file_are_recognised(string name, bool isIntruder) =>
        Assert.Equal(isIntruder ? name : null, CleanEnvironment.FirstIntruder(["OneDrive", name]));

    /// <summary>The source installer asks the same question, in another language.</summary>
    [Fact]
    public void The_source_installer_looks_for_the_same_ones() => Assert.Contains(
        "'^(COR|CORECLR|DOTNET|COMPlus)_(.*PROFIL.*|STARTUP_HOOKS|ADDITIONAL_DEPS|SHARED_STORE|GCName|GCPath"
            + "|SYSTEM_GLOBALIZATION_APPLOCALICU)$'",
        Support.SourceTree.Read("Install.ps1"));
}
