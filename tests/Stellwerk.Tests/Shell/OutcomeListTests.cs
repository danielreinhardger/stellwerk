using Stellwerk.Common;
using Stellwerk.Core;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Privacy;
using Stellwerk.Core.Settings;
using Stellwerk.Core.Topics;
using Stellwerk.Shell;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Shell;

public class OutcomeListTests : TemporaryFolder
{
    Engine Engine => new(new Journal(Folder), Operations.All, elevator: null);

    static ChangeItem Item(string operation, string target, string before, string after, ItemStatus status = ItemStatus.Done) =>
        new() { Op = operation, Target = target, Label = target, Before = before, After = after, Status = status };

    Outcome ResultOf(ChangeItem item, Direction direction = Direction.Apply) =>
        Assert.Single(OutcomeList.Of(BatchStep.Of([item]), Engine, direction));

    [Fact]
    public void Problems_come_first_and_bars_compare_with_the_heaviest()
    {
        var arranged = OutcomeList.Arrange(
        [
            new("small", "", null, Weight: 5), new("none", "", null), new("large", "", null, Weight: 20),
            new("bad", "", null, Problem: "no"),
        ]);
        Assert.Equal([("bad", 0), ("large", 1), ("small", 0.25), ("none", 0)], arranged.Select(o => (o.Name, o.Share)));
        Assert.Empty(OutcomeList.Arrange([]));
    }

    [Theory]
    [InlineData("wifi", "WlanSvc", "Automatic + sync task", "Disabled", "Wi-Fi", "off", "on")]
    [InlineData("inteltuning", @"SWC\VID8086_DTT_1.0", "on", "off", "Intel Dynamic Tuning", "off", "on")]
    [InlineData("task", @"\Microsoft\Windows\Autochk\Proxy", "on", "off", "Task Proxy", "off", "on")]
    [InlineData("printing", "Spooler", "on", "off", "Printing", "off", "on")]
    [InlineData("service", "NoSuchService", "Automatic", "Manual", "NoSuchService", "manual", "automatic")]
    public void Every_kind_of_change_says_its_new_state_in_a_word(string operation, string target, string before, string after, string name,
        string applied, string undone)
    {
        var item = Item(operation, target, before, after);
        Assert.Equal((name, applied), (ResultOf(item).Name, ResultOf(item).Amount));
        item.Status = ItemStatus.Undone;
        Assert.Equal(undone, ResultOf(item, Direction.Undo).Amount);
    }

    [Fact]
    public void Apps_are_uninstalled_or_have_a_version()
    {
        var removal = Item("winget", "Contoso.App", "1.0", "");
        removal.Label = "Uninstall Contoso App";
        var result = ResultOf(removal);
        Assert.Equal(("Contoso App", "uninstalled", Glyphs.Apps), (result.Name, result.Amount, result.Glyph));
        var update = Item("winget", "Contoso.App", "1.0", "2.0");
        update.Label = "Contoso App: 1.0 → 2.0";
        Assert.Equal(("Contoso App", "2.0"), (ResultOf(update).Name, ResultOf(update).Amount));
    }

    /// <summary>The states of a setting are registry values as JSON.</summary>
    [Fact]
    public void Settings_never_show_their_values()
    {
        var item = SettingOperation.Plan(SettingCatalog.Rules[0]);
        item.Status = ItemStatus.Done;
        Assert.Equal((SettingCatalog.Rules[0].Title, "set"), (ResultOf(item).Name, ResultOf(item).Amount));
    }

    [Fact]
    public void A_failure_has_a_reason_and_a_success_can_have_a_note()
    {
        var item = Item("printing", "Spooler", "off", "on", ItemStatus.Failed);
        Assert.Equal("Not done.", ResultOf(item).Problem);
        item.Message = "Windows did not turn it on.";
        Assert.Equal(("Windows did not turn it on.", ""), (ResultOf(item).Problem, ResultOf(item).Note));
        item.Status = ItemStatus.Done;
        Assert.Equal(("", "Windows did not turn it on."), (ResultOf(item).Problem, ResultOf(item).Note));
    }

    /// <summary>One change stands for all of its parts, and the question showed something else.</summary>
    [Fact]
    public void The_parts_of_noid_privacy_are_told_one_by_one()
    {
        var item = NoidOperation.Plan(NoidMode.Apply, new(["Privacy", "ASR"], Noid.KeepDns, Noid.RecommendedMode), "x.zip");
        item.Status = ItemStatus.Done;
        item.Data["parts"] = """[{"name":"ASR","success":true,"appliedCount":18},{"name":"Privacy","success":false,"appliedCount":0}]""";
        BatchStep[] steps = [new(item, Shown: new Entry { Title = "All of it" })];
        var results = OutcomeList.Of(steps, Engine, Direction.Apply);
        Assert.Equal([("Privacy", "", "Not applied. The log says why."), ("Attack surface reduction", "18 settings", "")],
            results.Select(r => (r.Name, r.Amount, r.Problem)));
        item.Data["parts"] = "{ broken";
        Assert.Equal("All of it", Assert.Single(OutcomeList.Of(steps, Engine, Direction.Apply)).Name);
    }

    [Fact]
    public void Names_of_the_question_only_count_when_there_is_one_per_change()
    {
        ChangeItem[] items = [Item("task", @"\x\a", "on", "off"), Item("task", @"\x\b", "on", "off")];
        Assert.Equal([@"\x\a", @"\x\b"], BatchStep.Of(items, [new Entry { Title = "One" }]).Select(step => step.Name));
        Assert.Equal(["One", "Two"], BatchStep.Of(items, [new Entry { Title = "One" }, new Entry { Title = "Two" }]).Select(s => s.Name));
    }
}
