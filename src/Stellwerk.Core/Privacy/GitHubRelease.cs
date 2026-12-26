using System.Net.Http.Headers;
using Stellwerk.Core.Common;

namespace Stellwerk.Core.Privacy;

/// <summary>
/// One file of an official GitHub release that was checked when its checksum was written down here. So it does not matter what the
/// internet, a cache folder or a plan says it is.
/// </summary>
public sealed record GitHubRelease(string Repository, string Tag, string File, string Sha256)
{
    const long LargestFile = 100 << 20;
    static readonly HttpClient Http = CreateClient();

    string Address => $"https://github.com/{Repository}/releases/download/{Tag}/{File}";

    static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10), MaxResponseContentBufferSize = LargestFile };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Stellwerk", "1.0"));
        return client;
    }

    public bool Matches(byte[] content) => Checksum.Of(content) == Sha256;

    /// <summary>Returns the path of the checked file. Downloads it only when it is not in the cache yet.</summary>
    public async Task<string> DownloadAsync(string cache)
    {
        Directory.CreateDirectory(cache);
        var target = Path.Combine(cache, File);
        if (System.IO.File.Exists(target) && Checksum.OfFile(target) == Sha256) return target;

        var content = await Http.GetByteArrayAsync(Address);
        if (!Matches(content)) throw new InvalidOperationException($"{File} is not the file that Stellwerk knows, so it was not saved.");
        await System.IO.File.WriteAllBytesAsync(target, content);
        return target;
    }
}
