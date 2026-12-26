using System.Runtime.InteropServices;

namespace Stellwerk.Shell;

/// <summary>A message of Windows itself, for when Stellwerk has no window.</summary>
static partial class MessageBox
{
    const uint YesNo = 4, OkCancel = 1, Warning = 0x30, Information = 0x40, SecondIsDefault = 0x100;
    const uint InFront = 0x10000 | 0x40000;
    /// <summary>
    /// Windows itself shows it then, so it also gets in front of an installer. It has no entry in the taskbar and stays when the program
    /// ends.
    /// </summary>
    const uint FromWindows = 0x20000;
    const int Ok = 1, Yes = 6;

    public static void Tell(string text) => Open(text, Information | InFront);
    public static bool Offer(string text) => Open(text, OkCancel | Information | InFront) == Ok;
    /// <summary>For the installer. Enter means no.</summary>
    public static bool Ask(string question) => Open(question, YesNo | Warning | SecondIsDefault | FromWindows) == Yes;

    static int Open(string text, uint look) => MessageBoxW(0, text, "Stellwerk", look);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int MessageBoxW(nint owner, string text, string title, uint look);
}
