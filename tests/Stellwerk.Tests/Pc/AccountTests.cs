using System.Security.Principal;
using Stellwerk.Core.Pc;

namespace Stellwerk.Tests.Pc;

public class AccountTests
{
    const string SomebodyElse = "S-1-5-21-1-2-3-1001";

    [Fact]
    public void Changes_to_things_of_another_user_are_refused()
    {
        Account.MustBeMine(Account.Me);
        Account.MustBeMine(Account.Me.ToLowerInvariant());
        var refused = Assert.Throws<InvalidOperationException>(() => Account.MustBeMine(SomebodyElse));
        Assert.Equal("This belongs to another user of this PC.", refused.Message);
        Assert.Throws<ArgumentException>(() => Account.MustBeMine(@".DEFAULT\x"));
    }

    /// <summary>GitHub runs the tests where nobody is signed in.</summary>
    [Fact]
    public void Windows_says_who_sits_in_front_of_the_screen()
    {
        if (Account.SignedIn is not { } user) return;
        Assert.StartsWith("S-1-", new SecurityIdentifier(user).Value);
        if (!Account.IsAdmin) Assert.Equal(Account.Me, user);
    }

    [Fact]
    public void Without_an_approval_there_are_no_extra_rights()
    {
        if (!Account.IsAdmin) Assert.False(Account.HasExtraRights);
    }
}
