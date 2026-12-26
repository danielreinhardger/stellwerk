using Stellwerk.Core.Pc;

namespace Stellwerk.Tests.Pc;

public class WebFileTests
{
    const int Small = 1000;

    static string ProblemWith(string address) =>
        Assert.Throws<InvalidOperationException>(() => WebFile.Get(new(address), Small)).Message;

    [Fact]
    public void Only_encrypted_addresses_are_opened() =>
        Assert.Throws<ArgumentException>(() => WebFile.Get(new("http://github.com/"), Small));

    /// <summary>Names that end like this never exist, so this also works without a connection.</summary>
    [Fact]
    public void A_missing_connection_is_explained() =>
        Assert.Equal("stellwerk.invalid could not be reached. Is this PC online?", ProblemWith("https://stellwerk.invalid/file"));

    [Theory]
    [InlineData(12002, "github.com did not answer in time.")]
    [InlineData(12175, "The connection to github.com is not secure, so nothing was downloaded.")]
    [InlineData(12999, "The download from github.com did not work (error 12999).")]
    public void Other_problems_are_explained_as_well(int error, string text) => Assert.Equal(text, WebFile.Explain(error, "github.com"));

    [Fact]
    public void What_is_too_large_is_refused() =>
        Assert.Equal("What github.com sends is too large.", ProblemWith("https://github.com/danielreinhardger/stellwerk"));
}
