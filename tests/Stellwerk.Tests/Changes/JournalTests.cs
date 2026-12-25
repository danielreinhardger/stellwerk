using Stellwerk.Core.Changes;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Changes;

public class JournalTests : TemporaryFolder
{
    Journal Journal => new(Folder);

    [Fact]
    public void A_damaged_file_is_reported_not_swallowed()
    {
        var damaged = Write("x.json", "{ nope");
        var history = Journal.Read();
        Assert.Empty(history.Sets);
        Assert.Equal([damaged], history.Unreadable);
    }

    [Theory]
    [InlineData("""{ "Items": null }""")]
    [InlineData("""{ "Items": [null] }""")]
    [InlineData("""{ "Items": [{ "Data": null }] }""")]
    public void An_incomplete_record_is_reported_too(string content)
    {
        var file = Write("x.json", content);
        Assert.Equal([file], Journal.Read().Unreadable);
    }

    [Fact]
    public void A_record_cannot_name_another_file_to_be_saved_to()
    {
        Write("x.json", """{ "Id": "..\\..\\elsewhere" }""");
        Assert.Equal("x", Journal.Read().Sets.Single().Id);
    }

    [Fact]
    public void The_newest_change_comes_first()
    {
        var now = DateTime.Now;
        foreach (var minutes in new[] { 2, 1, 3 }) Journal.Save(new() { Title = $"{minutes}", Time = now.AddMinutes(minutes) });
        Assert.Equal(["3", "2", "1"], Journal.Read().Sets.Select(s => s.Title));
    }

    [Fact]
    public void Runs_that_change_nothing_leave_no_record()
    {
        Journal.Save(new() { Journaled = false });
        var forgotten = new ChangeSet();
        Journal.Save(forgotten);
        Journal.Forget(forgotten);
        Assert.Empty(Directory.EnumerateFiles(Folder));
    }

    [Fact]
    public void Without_a_folder_there_is_no_history() => Assert.Empty(new Journal(In("missing")).Read().Sets);
}
