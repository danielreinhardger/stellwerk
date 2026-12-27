using Stellwerk.Core.Changes;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Running;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Running;

/// <summary>Nothing here has the rights to start or stop printing.</summary>
public class PrintOperationTests
{
    static (string Op, string Target, string? After)[] Steps(ChangeSet set) => [.. set.Items.Select(i => (i.Op, i.Target, i.After))];

    [Theory]
    [InlineData(true, StartType.Manual, "Turn on printing", "on")]
    [InlineData(true, StartType.Automatic, "Turn on printing", "on")]
    [InlineData(false, StartType.Manual, "Turn off printing", "off")]
    [InlineData(false, StartType.Disabled, "Turn off printing", "off")]
    public void Turning_it_on_or_off_changes_no_setting(bool on, string startType, string title, string after)
    {
        var set = PrintOperation.Plan(on, startType);
        Assert.Equal((title, false), (set.Title, set.Journaled));
        Assert.Equal([("printing", "Spooler", after)], Steps(set));
    }

    /// <summary>Otherwise it would be back after the next restart. Undo has to know both, so this one is kept.</summary>
    [Theory]
    [InlineData(StartType.Automatic)]
    [InlineData(StartType.AutomaticDelayed)]
    public void Off_also_means_that_it_no_longer_starts_with_Windows(string startType)
    {
        var set = PrintOperation.Plan(on: false, startType);
        Assert.True(set.Journaled);
        Assert.Equal([("printing", "Spooler", "off"), ("service", "Spooler", StartType.Manual)], Steps(set));
    }

    [Fact]
    public void A_disabled_service_is_set_to_manual_before_it_starts()
    {
        var set = PrintOperation.Plan(on: true, StartType.Disabled);
        Assert.True(set.Journaled);
        Assert.Equal([("service", "Spooler", StartType.Manual), ("printing", "Spooler", "on")], Steps(set));
    }

    [Fact]
    public void A_waiting_document_keeps_it_on()
    {
        if (WindowsServices.StartTypeOf(PrintOperation.Service) is null) return;      // some editions of Windows cannot print
        var (busy, done) = (new PrintOperation(() => true), new PrintOperation(() => false));
        var (off, on) = (PrintOperation.Plan(false, StartType.Manual).Items, PrintOperation.Plan(true, StartType.Manual).Items);
        Assert.StartsWith("A document is still waiting", Assert.Throws<InvalidOperationException>(() => busy.Prepare(off)).Message);
        busy.Prepare(on);
        done.Prepare(off);
        Assert.Equal(WindowsServices.IsRunning(PrintOperation.Service) ? "on" : "off", Assert.Single(off).Before);
        Assert.True(done.NeedsAdmin(off[0]));
    }

    /// <summary>Any program can write an undo record.</summary>
    [Fact]
    public void A_forged_record_is_refused_and_told_as_what_it_is()
    {
        var item = new ChangeItem { Op = PrintOperation.Id, Target = "Dhcp", Label = "Harmless", Before = "off", After = "off" };
        Assert.Throws<InvalidOperationException>(() => new PrintOperation().Undo(item, NoObserver.Progress(item)));
        Assert.Equal("Printing: on → off", Stellwerk.Core.Operations.LabelOf(item));
    }

    [Theory]
    [InlineData(0, 0, false)]
    [InlineData(2, 0, true)]
    [InlineData(2, 0x400, false)]         // offline: Windows keeps the documents until the printer is back
    [InlineData(1, 0x40, true)]
    public void Documents_count_unless_the_printer_is_offline(int jobs, int attributes, bool isBusy) =>
        Assert.Equal(isBusy, PrintQueue.IsBusy(new PrintQueue.Printer { Jobs = jobs, Attributes = attributes }));

    [Fact]
    public void Asking_Windows_for_waiting_documents_works() => _ = PrintQueue.IsBusy();
}
