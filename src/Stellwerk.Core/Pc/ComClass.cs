using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Stellwerk.Core.Pc;

/// <summary>Parts of Windows that are only there as COM objects, such as the task scheduler.</summary>
static partial class ComClass
{
    const uint InThisProgram = 1;       // CLSCTX_INPROC_SERVER
    const int NotRegistered = unchecked((int)0x80040154);       // REGDB_E_CLASSNOTREG
    static readonly Guid Anything = new("00000000-0000-0000-c000-000000000046");        // IUnknown, which every object has

    static ComClass() => KeepReady();

    /// <summary>These calls need COM, which a thread of .NET does not always have ready. This is for all of them.</summary>
    public static void KeepReady() => Marshal.ThrowExceptionForHR(CoIncrementMTAUsage(out _));

    /// <param name="kind">Its CLSID.</param>
    /// <param name="name">What to call it when this Windows does not have it.</param>
    /// <returns>To be cast to an interface that it has.</returns>
    public static object Create(Guid kind, string name)
    {
        var result = CoCreateInstance(kind, 0, InThisProgram, Anything, out var made);
        if (result == NotRegistered) throw new InvalidOperationException($"{name} is not available.");
        Marshal.ThrowExceptionForHR(result);
        return made;
    }

    /// <summary>
    /// The same error with the text that Windows has for it, or null when it has that already. .NET adds the text itself, but not in a
    /// program that is compiled in advance. To be asked in a "when", before another call can replace what Windows knows about it.
    /// </summary>
    public static Exception? Explain(Exception error) => RuntimeFeature.IsDynamicCodeSupported ? null : error switch
    {
        FileNotFoundException => new FileNotFoundException(TextOf(error.HResult)),
        UnauthorizedAccessException => new UnauthorizedAccessException(TextOf(error.HResult)),
        COMException => new COMException(TextOf(error.HResult), error.HResult),
        _ => null,
    };

    /// <summary>What the object itself said, such as "(11,19):Priority:x", or else what the code means. In the words of .NET.</summary>
    internal static string TextOf(int code)
    {
        if (GetErrorInfo(0, out var said) == 0 && said?.GetDescription() is { Length: > 0 } reason) return reason;
        var meaning = Marshal.GetPInvokeErrorMessage(code);
        return meaning.EndsWith($"(0x{code:x8})", StringComparison.Ordinal) ? $"0x{code:X8}" : $"{meaning} (0x{code:X8})";
    }

    [LibraryImport("combase.dll")] private static partial int CoIncrementMTAUsage(out nint cookie);
    [LibraryImport("combase.dll")]
    private static partial int CoCreateInstance(
        in Guid kind, nint outer, uint where, in Guid wanted, [MarshalAs(UnmanagedType.Interface)] out object made);
    [LibraryImport("oleaut32.dll")] private static partial int GetErrorInfo(uint reserved, out IErrorInfo? said);
}

/// <summary>What script languages call. Stellwerk does not, but many interfaces begin with these functions.</summary>
[GeneratedComInterface, Guid("00020400-0000-0000-c000-000000000046")]
partial interface IDispatch
{
    uint GetTypeInfoCount();
    nint GetTypeInfo(uint index, uint language);
    void GetIDsOfNames(in Guid reserved, nint names, uint count, uint language, nint ids);
    void Invoke(int id, in Guid reserved, uint language, ushort how, nint arguments, nint result, nint error, nint wrongArgument);
}

/// <summary>What an object says about the last error on this thread.</summary>
[GeneratedComInterface, Guid("1cf2b120-547d-101b-8e65-08002b2bd119")]
partial interface IErrorInfo
{
    Guid GetInterface();
    [return: MarshalAs(UnmanagedType.BStr)] string GetSource();
    [return: MarshalAs(UnmanagedType.BStr)] string GetDescription();
}

/// <summary>A text, or null for nothing, where Windows takes a value of any kind.</summary>
[CustomMarshaller(typeof(string), MarshalMode.Default, typeof(Variant))]
static class Variant
{
    const ushort Text = 8;      // VT_BSTR

    /// <summary>VARIANT. With only zeros it is an empty one.</summary>
    public struct Native
    {
        public ushort Kind, Reserved1, Reserved2, Reserved3;
        /// <summary>The second one is for kinds that Stellwerk does not use.</summary>
        public nint Content, MoreContent;
    }

    public static Native ConvertToUnmanaged(string? text) =>
        text is null ? default : new() { Kind = Text, Content = Marshal.StringToBSTR(text) };

    public static string? ConvertToManaged(Native value) => value.Kind == Text ? Marshal.PtrToStringBSTR(value.Content) : null;

    public static void Free(Native value) => Marshal.FreeBSTR(value.Content);
}
