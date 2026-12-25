using System.Security.Cryptography;

namespace Stellwerk.Core.Common;

/// <summary>SHA-256 as lower-case text, the way GitHub publishes it.</summary>
public static class Checksum
{
    public static string Of(byte[] content) => Convert.ToHexStringLower(SHA256.HashData(content));

    public static string OfFile(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }
}
