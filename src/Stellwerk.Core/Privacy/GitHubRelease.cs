using Stellwerk.Core.Common;
using Stellwerk.Core.Pc;

namespace Stellwerk.Core.Privacy;

/// <summary>
/// One file of an official GitHub release that was checked when its checksum was written down here. So it does not matter what the
/// internet, a cache folder or a plan says it is.
/// </summary>
public sealed record GitHubRelease(string Repository, string Tag, string File, string Sha256)
{
    const int LargestFile = 100 << 20;

    Uri Address => new($"https://github.com/{Repository}/releases/download/{Tag}/{File}");

    public bool Matches(byte[] content) => Checksum.Of(content) == Sha256;

    /// <summary>Returns the path of the checked file. Call it in the background, because it downloads what is not in the cache.</summary>
    public string Download(string cache)
    {
        Directory.CreateDirectory(cache);
        var target = Path.Combine(cache, File);
        if (System.IO.File.Exists(target) && Checksum.OfFile(target) == Sha256) return target;

        var content = WebFile.Get(Address, LargestFile);
        if (!Matches(content)) throw new InvalidOperationException($"{File} is not the file that Stellwerk knows, so it was not saved.");
        System.IO.File.WriteAllBytes(target, content);
        return target;
    }
}
