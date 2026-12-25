using System.Net.Http;
using System.Text;
using Stellwerk.Core.Common;
using Stellwerk.Core.Privacy;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Privacy;

public class GitHubReleaseTests : TemporaryFolder
{
    static readonly byte[] Content = Encoding.UTF8.GetBytes("content");
    /// <summary>No such user can exist, because a name must not begin with a hyphen. So a download always fails.</summary>
    static readonly GitHubRelease Release = new("-/x", "v1", "x.zip", Checksum.Of(Content));

    [Fact]
    public void Only_the_known_content_matches()
    {
        Assert.True(Release.Matches(Content));
        Assert.False(Release.Matches([.. Content, 0]));
    }

    [Fact]
    public async Task A_checked_file_is_not_downloaded_again()
    {
        var file = Write("x.zip", "content");
        Assert.Equal(file, await Release.DownloadAsync(Folder));
    }

    [Fact]
    public async Task A_planted_file_is_never_taken_from_the_cache()
    {
        Write("x.zip", "planted");
        await Assert.ThrowsAsync<HttpRequestException>(() => Release.DownloadAsync(Folder));
    }
}
