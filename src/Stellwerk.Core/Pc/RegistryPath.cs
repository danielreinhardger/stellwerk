using System.Runtime.InteropServices;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace Stellwerk.Core.Pc;

/// <summary>Where an open registry key really is. The registry has links too, and programs can put some into the user's part.</summary>
static partial class RegistryPath
{
    const int NameInformation = 3, LengthField = sizeof(int), LongestName = 64 * 1024;

    /// <summary>Throws when the key is not the one that was meant, because something on the way to it is a link.</summary>
    /// <param name="path">What was meant: the id of a user and the path in that user's part.</param>
    public static void MustBe(RegistryKey key, string path)
    {
        if (!Of(key).Equals(@"\REGISTRY\USER\" + path, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("This registry key is a link to another one, so nothing was changed.");
    }

    /// <summary>The path as Windows itself calls it, such as \REGISTRY\USER\S-1-5-21-…\Software.</summary>
    internal static string Of(RegistryKey key)
    {
        var answer = new byte[LengthField + LongestName];
        var status = NtQueryKey(key.Handle, NameInformation, answer, answer.Length, out _);
        if (status != 0) throw new InvalidOperationException($"Windows does not say which registry key this is (0x{status:X8}).");
        return new(MemoryMarshal.Cast<byte, char>(answer.AsSpan(LengthField, BitConverter.ToInt32(answer))));
    }

    [LibraryImport("ntdll.dll")]
    private static partial int NtQueryKey(SafeRegistryHandle key, int what, [Out] byte[] answer, int size, out int needed);
}
