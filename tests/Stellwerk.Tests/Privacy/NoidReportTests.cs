using Stellwerk.Core.Privacy;

namespace Stellwerk.Tests.Privacy;

public class NoidReportTests
{
    const string Output = "some text\nNOID_RESULT_JSON=" + """{"status":"Failed","modules":[{"name":"Privacy","success":false},"""
        + """{"name":"ASR","success":true,"appliedCount":18},{"name":"AdvancedSecurity","success":false}]}""" + "\nmore text";

    [Fact]
    public void Reads_what_became_of_each_part()
    {
        var report = NoidReport.In(Output);
        Assert.Equal("Failed", report.Status);
        NoidPart[] parts = [new("Privacy", 0, false), new("Attack surface reduction", 18, true), new("Advanced security", 0, false)];
        Assert.Equal(parts, report.Parts);
        Assert.Equal(report.Parts, NoidReport.PartsIn(report.PartsAsText));
    }

    [Theory]
    [InlineData("")]
    [InlineData("NOID_RESULT_JSON={}")]
    public void An_output_without_a_report_has_no_parts(string output) =>
        Assert.True(NoidReport.In(output) is { Status: null, Parts.Count: 0, PartsAsText: null });

    [Theory]
    [InlineData(null)]
    [InlineData("{ broken")]
    [InlineData("5")]
    [InlineData("""[{"name":5}]""")]
    public void Anything_unexpected_in_a_record_counts_as_nothing(string? text) => Assert.Empty(NoidReport.PartsIn(text));

    /// <summary>What a run left behind in which two parts failed before they changed anything.</summary>
    [Fact]
    public void A_run_that_worked_in_part_says_what_is_missing()
    {
        var (report, none) = (NoidReport.In(Output), NoidReport.In(""));
        Assert.Equal("Not applied: Privacy, Advanced security. The log says why. What was changed can be undone.",
            NoidOperation.Judge(4, report, isPreview: false, hasBackup: true));
        Assert.Equal("noid-privacy finished with status unknown (code 4). What was changed can be undone.",
            NoidOperation.Judge(4, none, isPreview: false, hasBackup: true));
        var nothing = Assert.Throws<InvalidOperationException>(() => NoidOperation.Judge(4, report, isPreview: false, hasBackup: false));
        Assert.Equal("noid-privacy stopped with code 4 (Failed). See the log above.", nothing.Message);
        Assert.Equal("Restart Windows to finish.", NoidOperation.Judge(10, none, isPreview: false, hasBackup: true));
        Assert.Null(NoidOperation.Judge(0, none, isPreview: false, hasBackup: true));
    }
}
