using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Stellwerk.Core.Pc;

/// <summary>What the process list leaves out. Null when Windows does not tell, for example about programs with more rights.</summary>
public static unsafe class ProcessDetails
{
    const int BasicInformation = 0, CommandLineInformation = 60;
    const int LongestAnswer = 1 << 20;

    public static string? PathOf(int pid)
    {
        using var process = ProcessAccess.Open(pid, ProcessRights.QueryLimited);
        if (process is null) return null;
        var path = new StringBuilder(1024);
        var length = path.Capacity;
        return QueryFullProcessImageNameW(process, 0, path, ref length) ? path.ToString() : null;
    }

    public static string? CommandLineOf(int pid)
    {
        using var process = ProcessAccess.Open(pid, ProcessRights.QueryLimited);
        if (process is null) return null;
        NtQueryInformationProcess(process, CommandLineInformation, null, 0, out var needed);
        if (needed is <= 0 or > LongestAnswer) return null;
        var answer = new byte[needed];
        fixed (byte* at = answer)
        {
            if (NtQueryInformationProcess(process, CommandLineInformation, at, needed, out _) != 0) return null;
            var text = (UnicodeString*)at;      // points to characters behind it in the same answer
            return text->Characters == null ? null : new string(text->Characters, 0, text->Bytes / sizeof(char));
        }
    }

    /// <summary>The folder a program was started in, for programs of this user.</summary>
    public static string? FolderOf(int pid)
    {
        using var process = ProcessAccess.Open(pid, ProcessRights.QueryLimited | ProcessRights.ReadMemory);
        if (process is null) return null;

        BasicProcess basic;
        if (NtQueryInformationProcess(process, BasicInformation, (byte*)&basic, sizeof(BasicProcess), out _) != 0) return null;
        if (basic.EnvironmentBlock == 0) return null;

        nint parameters;
        UnicodeString folder;
        if (!Copy(process, basic.EnvironmentBlock + ParametersInEnvironmentBlock, &parameters, sizeof(nint))) return null;
        if (!Copy(process, parameters + FolderInParameters, &folder, sizeof(UnicodeString)) || folder.Bytes == 0) return null;

        var text = new char[folder.Bytes / sizeof(char)];       // the other program decides about the number, so it can be odd
        fixed (char* at = text) if (!Copy(process, (nint)folder.Characters, at, text.Length * sizeof(char))) return null;
        var path = new string(text);
        return path.Length > @"C:\".Length ? path.TrimEnd('\\') : path;
    }

    static bool Copy(SafeProcessHandle process, nint from, void* to, int bytes) => ReadProcessMemory(process, from, to, bytes, out _);

    const int ParametersInEnvironmentBlock = 0x20, FolderInParameters = 0x38;

    /// <summary>PROCESS_BASIC_INFORMATION.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 48)]
    struct BasicProcess
    {
        [FieldOffset(8)] public nint EnvironmentBlock;
    }

    [StructLayout(LayoutKind.Explicit, Size = 16)]
    struct UnicodeString
    {
        [FieldOffset(0)] public ushort Bytes;
        [FieldOffset(8)] public char* Characters;
    }

    [DllImport("ntdll.dll")]
    static extern int NtQueryInformationProcess(SafeProcessHandle process, int what, byte* buffer, int size, out int needed);
    [DllImport("kernel32.dll")]
    static extern bool ReadProcessMemory(SafeProcessHandle process, nint from, void* to, nint size, out nint read);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern bool QueryFullProcessImageNameW(SafeProcessHandle process, uint flags, StringBuilder path, ref int length);
}
