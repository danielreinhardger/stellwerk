using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Stellwerk.Core.Pc;

/// <summary>A connection of WinHTTP, or something that belongs to one.</summary>
sealed class WebHandle() : SafeHandleZeroOrMinusOneIsInvalid(ownsHandle: true)
{
    protected override bool ReleaseHandle() => WinHttpCloseHandle(handle);

    [DllImport("winhttp.dll")] static extern bool WinHttpCloseHandle(nint handle);
}

/// <summary>
/// Gets a file from the web with what Windows brings along, including its encryption, its certificates and its proxy settings. The client
/// of .NET has all of that as well, but inside the program, which would then be 2 MB larger for one file.
/// </summary>
static unsafe class WebFile
{
    const int AutomaticProxy = 4, Encrypted = 0x00800000, StatusAsNumber = 19 | 0x20000000, Fine = 200;
    const int TimedOut = 12002, NoSuchHost = 12007, NoConnection = 12029, NotTrusted = 12175;

    /// <summary>Waits for all of it, so call it in the background. Windows gives up after half a minute without an answer.</summary>
    /// <param name="address">Has to begin with https. Windows does not follow an answer that leads to anything else.</param>
    /// <param name="largest">In bytes. Anything that goes on after that is refused.</param>
    public static byte[] Get(Uri address, int largest)
    {
        if (address.Scheme != Uri.UriSchemeHttps) throw new ArgumentException("Only encrypted addresses.", nameof(address));
        using var session = WinHttpOpen("Stellwerk", AutomaticProxy, null, null, 0);
        Check(!session.IsInvalid, address);
        using var connection = WinHttpConnect(session, address.Host, (ushort)address.Port, 0);
        Check(!connection.IsInvalid, address);
        using var request = WinHttpOpenRequest(connection, "GET", address.PathAndQuery, null, null, 0, Encrypted);
        Check(!request.IsInvalid, address);
        Check(WinHttpSendRequest(request, null, 0, 0, 0, 0, 0) && WinHttpReceiveResponse(request, 0), address);

        var size = sizeof(int);
        Check(WinHttpQueryHeaders(request, StatusAsNumber, null, out var status, ref size, 0), address);
        if (status != Fine) throw new InvalidOperationException($"{address.Host} does not have this file right now (answer {status}).");
        return ReadAll(request, address, largest);
    }

    static byte[] ReadAll(WebHandle request, Uri address, int largest)
    {
        var content = new MemoryStream();
        var part = new byte[64 << 10];
        while (true)
        {
            int read;
            fixed (byte* start = part) Check(WinHttpReadData(request, start, part.Length, out read), address);
            if (read == 0) return content.ToArray();
            if (content.Length + read > largest) throw new InvalidOperationException($"What {address.Host} sends is too large.");
            content.Write(part, 0, read);
        }
    }

    static void Check(bool worked, Uri address)
    {
        if (!worked) throw new InvalidOperationException(Explain(Marshal.GetLastPInvokeError(), address.Host));
    }

    internal static string Explain(int error, string host) => error switch
    {
        NoSuchHost or NoConnection => $"{host} could not be reached. Is this PC online?",
        TimedOut => $"{host} did not answer in time.",
        NotTrusted => $"The connection to {host} is not secure, so nothing was downloaded.",
        _ => $"The download from {host} did not work (error {error}).",
    };

    [DllImport("winhttp.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern WebHandle WinHttpOpen(string program, int access, string? proxy, string? exceptions, int flags);
    [DllImport("winhttp.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern WebHandle WinHttpConnect(WebHandle session, string host, ushort port, int reserved);
    [DllImport("winhttp.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern WebHandle WinHttpOpenRequest(
        WebHandle connection, string verb, string path, string? version, string? referrer, nint accepted, int flags);
    [DllImport("winhttp.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool WinHttpSendRequest(WebHandle request, string? headers, int length, nint body, int bytes, int allBytes, nint context);
    [DllImport("winhttp.dll", SetLastError = true)] static extern bool WinHttpReceiveResponse(WebHandle request, nint reserved);
    [DllImport("winhttp.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool WinHttpQueryHeaders(WebHandle request, int what, string? name, out int value, ref int size, nint index);
    [DllImport("winhttp.dll", SetLastError = true)]
    static extern bool WinHttpReadData(WebHandle request, byte* content, int bytes, out int read);
}
