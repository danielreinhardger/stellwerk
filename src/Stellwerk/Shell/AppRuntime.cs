using System.Diagnostics;
using Microsoft.Windows.ApplicationModel.DynamicDependency;
using Microsoft.WindowsAppSDK;

namespace Stellwerk.Shell;

/// <summary>
/// The Windows App Runtime, which draws the window. Microsoft provides it for all apps together. Taking it
/// along would make the installer about ten times as big.
/// </summary>
static class AppRuntime
{
    const string InWinget = "Microsoft.WindowsAppRuntime.2";

    /// <summary>Offers to get it when it is missing. False when there is still none.</summary>
    public static bool GetReady()
    {
        if (IsReady()) return true;
        if (!MessageBox.Offer("Stellwerk needs the Windows App Runtime 2.7 for its window. It is free and comes from Microsoft, and other "
            + "apps can use it too.\n\nOK gets it with winget, the package manager of Windows. A black window shows the progress. After "
            + "that, Stellwerk opens."))
        {
            return false;
        }
        Get();
        if (IsReady()) return true;
        MessageBox.Tell("The Windows App Runtime is still missing. You can also get it from Microsoft yourself: search for "
            + "\"Windows App SDK downloads\" and install the runtime for x64.");
        return false;
    }

    /// <summary>The one that Stellwerk was built with, or a newer one. Without the last number, Windows would accept any 2.x.</summary>
    static bool IsReady() => Bootstrap.TryInitialize(Release.MajorMinor, Release.VersionTag,
        new PackageVersion(Microsoft.WindowsAppSDK.Runtime.Version.UInt64), Bootstrap.InitializeOptions.None, out _);

    static void Get()
    {
        // With its full path, because Windows would first look for it in the folder from which Stellwerk was started.
        var apps = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var winget = Path.Combine(apps, @"Microsoft\WindowsApps\winget.exe");
        try
        {
            using var run = Process.Start(winget, ["install", "--exact", "--id", InWinget, "--source", "winget"]);
            run.WaitForExit();
        }
        catch (System.ComponentModel.Win32Exception) { /* there is no winget, and the message that follows says what else to do */ }
    }
}
