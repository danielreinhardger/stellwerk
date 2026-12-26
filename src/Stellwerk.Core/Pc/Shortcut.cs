using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Stellwerk.Core.Pc;

/// <summary>What a shortcut (.lnk) says about itself.</summary>
public static class Shortcut
{
    const uint ReadOnly = 0;
    const int LongestText = 1024;

    /// <summary>
    /// Icon = "file,index", or only ",0" when it has none of its own. Target = the file it opens, or "" when it opens something else.
    /// A shortcut that is missing or damaged has neither.
    /// </summary>
    public static unsafe (string Icon, string Target) Read(string link)
    {
        var shortcut = (IShellLink)ComClass.Create(IShellLink.Kind, "ShellLink");
        _ = ((IPersistFile)shortcut).Load(link, ReadOnly);      // one that cannot be read stays empty
        var text = stackalloc char[LongestText];
        text[0] = '\0';
        _ = shortcut.GetIconLocation(text, LongestText, out var index);
        var icon = FormattableString.Invariant($"{new string(text)},{index}");
        text[0] = '\0';
        _ = shortcut.GetPath(text, LongestText, 0, 0);
        return (icon, new(text));
    }
}

// As Windows defines them. The order must stay, and an interface may only end early, never leave one out (PackageInterfaces.cs). Ids and
// order come from ShObjIdl_core.h and objidl.h in the Windows SDK.

[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16), Guid("000214f9-0000-0000-c000-000000000046")]
unsafe partial interface IShellLink
{
    /// <summary>ShellLink.</summary>
    static readonly Guid Kind = new("00021401-0000-0000-c000-000000000046");

    [PreserveSig] int GetPath(char* file, int length, nint details, uint how);
    nint GetIdList();
    void SetIdList(nint list);
    void GetDescription(char* text, int length);
    void SetDescription(string text);
    void GetWorkingDirectory(char* folder, int length);
    void SetWorkingDirectory(string folder);
    void GetArguments(char* arguments, int length);
    void SetArguments(string arguments);
    ushort GetHotkey();
    void SetHotkey(ushort key);
    int GetShowCommand();
    void SetShowCommand(int command);
    [PreserveSig] int GetIconLocation(char* file, int length, out int index);
}

[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16), Guid("0000010b-0000-0000-c000-000000000046")]
partial interface IPersistFile
{
    /// <summary>From IPersist.</summary>
    Guid GetClassId();
    [PreserveSig] int IsDirty();
    [PreserveSig] int Load(string file, uint mode);
}
