using Stellwerk.Core.Pc;

namespace Stellwerk.Tests.Pc;

/// <summary>
/// These calls find their function by its position. A wrong position would not be an error but another function, so this asks Windows.
/// </summary>
public class InstalledPackageTests
{
    const string Unknown = "Nobody.Knows.This_8wekyb3d8bbwe";

    [Fact]
    public void Every_package_can_be_read_and_makes_sense()
    {
        foreach (var package in InstalledPackage.All())
        {
            Assert.StartsWith(package.Name + "_", package.FamilyName);
            Assert.StartsWith($"{package.Name}_{package.Version}_", package.FullName);
            Assert.InRange(package.Installed, new DateTime(2000, 1, 1), DateTime.Now.AddDays(1));
            Assert.True(Enum.IsDefined(package.Signature));
            Assert.Contains(package.FullName, InstalledPackage.OfFamily(package.FamilyName).Select(p => p.FullName));
            _ = (package.IsFramework, package.IsOptional, package.IsResource);
        }
    }

    [Fact]
    public void Nothing_is_found_for_an_unknown_name() => Assert.Empty(InstalledPackage.OfFamily(Unknown));

    [Fact]
    public void Windows_says_why_it_cannot_bring_back_an_app_it_does_not_have() =>
        Assert.NotEmpty(Assert.Throws<InvalidOperationException>(() => InstalledPackage.Register(Unknown)).Message);

    /// <summary>Only where a harmless app is there for it, as on the computer that builds a release (installer/TrialApp.ps1).</summary>
    [Fact]
    public void A_package_can_be_removed()
    {
        if (Environment.GetEnvironmentVariable("STELLWERK_TRIAL_APP") is not { Length: > 0 } family) return;
        Assert.Equal("Trial app", Assert.Single(InstalledPackage.OfFamily(family)).DisplayName);

        InstalledPackage.OfFamily(family).Single().Remove();

        Assert.Empty(InstalledPackage.OfFamily(family));
    }
}
