using System.Text.Json.Nodes;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Common;
using Stellwerk.Core.Privacy;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Privacy;

public class NoidCheckTests : TemporaryFolder
{
    static readonly DateTime Time = new(2026, 12, 27, 20, 7, 19, DateTimeKind.Utc);

    /// <summary>The numbers of a real PC. The security baseline is one part and three areas.</summary>
    static readonly string Export = new JsonObject
    {
        ["PrivacyMode"] = "Strict",
        ["AllSettings"] = new JsonArray(
            Area("Registry", 331, ["", "", "", ""]), Area("AuditPolicies", 23), Area("SecurityTemplate", 67), Area("ASR", 18),
            Area("DNS", 0, ["Primary IPv4"]), Area("Privacy", 0, notChecked: 127), Area("AntiAI", 40),
            Area("EdgeHardening", 27, notChecked: 1, byChoice: 1),
            Area("AdvancedSecurity", 21, ["Firewall: " + new string('x', 100), "NetBIOS"], notChecked: 17)),
    }.ToJsonString();

    static JsonObject Area(string name, int passed, string[]? failed = null, int notChecked = 0, int byChoice = 0) => new()
    {
        ["Category"] = name,
        ["Passed"] = passed,
        ["NotChecked"] = notChecked,
        ["NotCheckedDeliberate"] = byChoice,
        ["NotApplicable"] = 3,
        ["FailedDetails"] = failed is [var single]
            ? new JsonObject { ["Check"] = single }     // PowerShell writes a list with one entry as that entry
            : new JsonArray([.. (failed ?? []).Select(text => new JsonObject { ["Path"] = "HKLM", ["Setting"] = text })]),
    };

    static NoidPartCheck Part(int inPlace, int different = 0, int unknown = 0) =>
        new("ASR", inPlace, [.. Enumerable.Repeat("x", different)], unknown);

    [Fact]
    public void An_export_tells_how_much_of_each_part_is_in_place()
    {
        var check = NoidCheck.In(Export, Time);
        Assert.Equal((Time, "Strict"), (check.Time, check.PrivacyLevel));
        Assert.Equal(Noid.Modules.Select(module => module.Id), check.Parts.Select(part => part.Id));
        Assert.Equal("527 of 678 settings are in place.", check.Summary);
        Assert.Equal(
            [
                ("Privacy", "not set up"), ("Windows AI", "in place"), ("Microsoft Edge", "in place"), ("Encrypted DNS", "not set up"),
                ("Attack surface reduction", "in place"), ("Security baseline", "421 of 425 in place"),
                ("Advanced security", "21 of 40 in place"),
            ],
            check.Results.Select(result => (result.Name, result.InShort)));
        Assert.Null(check.Of("Something else"));
    }

    [Fact]
    public void Settings_with_another_value_have_a_name()
    {
        var check = NoidCheck.In(Export, Time);
        Assert.Equal(["Primary IPv4"], check.Of("DNS")!.Different);
        Assert.Equal(["Firewall: " + new string('x', 70) + "…", "NetBIOS"], check.Of("AdvancedSecurity")!.Different);
        Assert.Equal(["?", "?", "?", "?"], check.Of("SecurityBaseline")!.Different);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"AllSettings":[{"Category":"ASR","Passed":18}]}""")]
    public void A_check_that_leaves_out_a_part_is_no_check(string export) =>
        Assert.Throws<InvalidDataException>(() => NoidCheck.In(export, Time));

    /// <summary>Windows comes with some of the settings, and an update can reset a few.</summary>
    [Fact]
    public void A_part_is_set_up_when_nearly_all_of_it_is_in_place()
    {
        Assert.True(Part(18) is { IsSetUp: true, IsComplete: true });
        Assert.True(Part(421, different: 4) is { IsSetUp: true, IsComplete: false });
        Assert.True(Part(9, unknown: 1) is { IsSetUp: true, IsComplete: false });
        Assert.True(Part(89, different: 11) is { IsSetUp: false, IsComplete: false });
        Assert.True(Part(0) is { IsSetUp: false, IsComplete: false });      // nothing applies here, or all is left out on purpose
    }

    [Fact]
    public void The_last_check_is_remembered_until_something_changes()
    {
        var note = new NoidCheckNote(Folder);
        Assert.Null(note.Read());
        note.Forget();
        note.Write(NoidCheck.In(Export, Time));
        Assert.Equivalent(NoidCheck.In(Export, Time), note.Read(), strict: true);
        note.Forget();
        Assert.Null(note.Read());
        Write("last-check.json", "{ half a no");
        Assert.Null(note.Read());
    }

    [Fact]
    public void Result_of_a_check_is_told_part_by_part()
    {
        var item = NoidOperation.Plan(NoidMode.Verify, new([], Noid.KeepDns, Noid.RecommendedMode), "x.zip");
        Assert.Null(NoidOperation.CheckOf(item));
        item.Data["verify"] = Json.Write(NoidCheck.In(Export, Time), PrivacyJson.Default.NoidCheck);
        Assert.Equal(NoidCheck.In(Export, Time).Results, new NoidOperation().ResultsOf(item, Direction.Apply));
    }
}
