using Stellwerk.Common;
using Stellwerk.Core.Changes;
using Stellwerk.Lists;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Lists;

public class ListModelTests
{
    static Row Thing(string title, RowGroup? group = null, bool recommended = false, string failure = "", string detail = "") =>
        new(group ?? FakeList.First)
        {
            Title = title,
            Detail = detail,
            IsRecommended = recommended,
            Change = () => FakeOperation.Plan(title, failure),
        };

    static Row Fixed(string title, RowGroup? group = null) => new(group ?? FakeList.First) { Title = title };

    static IEnumerable<string> Titles(GroupView group) => group.Rows.Select(r => r.Title);

    [Fact]
    public async Task Rows_appear_in_their_groups_and_empty_groups_are_marked()
    {
        using var page = await TestPage.WithAsync(() => [Thing("b"), Thing("x", FakeList.Folded), Thing("a"), Thing("y", FakeList.Folded)]);
        Assert.Equal(["b", "a"], Titles(page[FakeList.First]));
        Assert.True(page[FakeList.Second].IsEmpty);
        Assert.Equal("First", page[FakeList.First].Header);
        Assert.Equal("Folded (2)", page[FakeList.Folded].Header);
        Assert.False(page[FakeList.Folded].IsOpen);
    }

    [Fact]
    public async Task A_part_that_is_read_again_replaces_only_itself()
    {
        var visit = 0;
        using var page = new TestPage(sink =>
        {
            visit++;
            if (visit == 1) sink.ShowRows("quick", [Thing("quick")]);
            sink.ShowRows("slow", [Thing("slow " + visit)]);
            return Task.CompletedTask;
        });
        await page.Model.LoadAsync();
        await page.Model.LoadAsync();
        Assert.Equal(["quick", "slow 2"], Titles(page[FakeList.First]));
    }

    [Fact]
    public async Task Search_looks_at_title_and_detail_and_ignores_case_and_outer_spaces()
    {
        using var page = await TestPage.WithAsync(() => [Thing("Camera"), Thing("Scanner", detail: "needs the CAMERA"), Thing("Phone")]);
        page.Model.SearchText = "  camera ";        // no "i", which has other capitals in Turkish
        Assert.Equal(["Camera", "Scanner"], Titles(page[FakeList.First]));
        page.Model.SearchText = "";
        Assert.Equal(3, page[FakeList.First].Rows.Count);
    }

    [Fact]
    public async Task Search_opens_folded_groups_with_a_hit_and_they_stay_open()
    {
        using var page = await TestPage.WithAsync(() => [Thing("one"), Thing("two", FakeList.Folded)]);
        page.Model.SearchText = "one";
        Assert.False(page[FakeList.Folded].IsOpen);
        page.Model.SearchText = "two";
        Assert.True(page[FakeList.Folded].IsOpen);
        page.Model.SearchText = "";
        Assert.True(page[FakeList.Folded].IsOpen);
    }

    [Fact]
    public async Task A_group_that_someone_opened_stays_open_when_the_list_is_read_again()
    {
        using var page = await TestPage.WithAsync(() => [Thing("one", FakeList.Folded)]);
        page[FakeList.Folded].IsOpen = true;
        await page.Model.LoadAsync();
        Assert.True(page[FakeList.Folded].IsOpen);
    }

    /// <summary>Otherwise UI Automation, and with it every screen reader, no longer finds the rows that are still the same.</summary>
    [Fact]
    public async Task Groups_are_made_anew_when_their_rows_change()
    {
        using var page = await TestPage.WithAsync(() => [Thing("one"), Thing("two")]);
        var before = page[FakeList.First];
        page.Model.SearchText = "one";
        Assert.NotSame(before, page[FakeList.First]);
    }

    [Fact]
    public async Task A_search_without_a_hit_says_so()
    {
        using var page = await TestPage.WithAsync(() => [Thing("one")]);
        page.Model.SearchText = " two ";
        Assert.Equal(new Placeholder(Glyphs.Search, "Nothing matches \"two\"."), page.Model.Placeholder);
        page.Model.SearchText = "one";
        Assert.Null(page.Model.Placeholder);
    }

    static IReadOnlyList<Row> DifferentThings() =>
    [
        new(FakeList.First) { Title = "b", Size = 1, Date = new(2026, 3, 1) },
        new(FakeList.First) { Title = "C", Size = 3 },
        new(FakeList.First) { Title = "a", Size = 2, Date = new(2026, 5, 1) },
    ];

    [Theory]
    [InlineData("Sort by name", "a", "b", "C")]
    [InlineData("Largest first", "C", "a", "b")]
    [InlineData("Newest first", "a", "b", "C")]
    public async Task Rows_follow_the_chosen_order(string order, params string[] titles)
    {
        using var page = await TestPage.WithAsync(DifferentThings, sorts: true);
        page.Model.Order = page.Model.Orders.Single(o => o.Name == order);
        Assert.Equal(titles, Titles(page[FakeList.First]));
    }

    [Fact]
    public async Task Lists_that_do_not_sort_keep_the_order_in_which_they_were_read()
    {
        using var page = await TestPage.WithAsync(DifferentThings);
        Assert.Equal(["b", "C", "a"], Titles(page[FakeList.First]));
    }

    [Fact]
    public async Task The_bar_counts_what_is_selected()
    {
        using var page = await TestPage.WithAsync(() => [Thing("a"), Thing("b"), Fixed("c")]);
        Assert.False(page.Model.ShowsBar);
        foreach (var title in new[] { "a", "b", "c" }) page.Model.Toggle(page[title]);
        Assert.Equal((true, "2 selected"), (page.Model.ShowsBar, page.Model.SelectionText));
        page.Model.Toggle(page["a"]);
        Assert.Equal("1 selected", page.Model.SelectionText);
        page.Model.ClearSelection();
        Assert.False(page.Model.ShowsBar);
        Assert.False(page["b"].IsSelected);
    }

    [Fact]
    public async Task Selected_rows_stay_selected_when_the_search_hides_them()
    {
        using var page = await TestPage.WithAsync(() => [Thing("a"), Thing("b")]);
        page.Model.Toggle(page["a"]);
        page.Model.SearchText = "b";
        Assert.Equal("1 selected", page.Model.SelectionText);
    }

    [Fact]
    public async Task The_recommended_button_counts_down_and_disappears()
    {
        using var page = await TestPage.WithAsync(() => [Thing("a", recommended: true), Thing("b", recommended: true), Thing("c")]);
        Assert.Equal("Select 2 recommended", page.Model.RecommendText);
        page.Model.Toggle(page["a"]);
        Assert.Equal("Select the recommended one", page.Model.RecommendText);
        page.Model.SelectRecommended();
        Assert.Equal("", page.Model.RecommendText);
        Assert.Equal((true, true, false), (page["a"].IsSelected, page["b"].IsSelected, page["c"].IsSelected));
    }

    [Fact]
    public async Task The_message_makes_room_only_for_the_bar_of_the_page_on_screen()
    {
        using var page = await TestPage.WithAsync(() => [Thing("a")]);
        page.Model.Toggle(page["a"]);
        Assert.False(page.Messages.IsRaised);
        page.Model.IsVisible = true;
        Assert.True(page.Messages.IsRaised);
        page.Model.ClearSelection();
        Assert.False(page.Messages.IsRaised);
        page.Model.Toggle(page["a"]);
        Assert.True(page.Messages.IsRaised);
        page.Model.IsVisible = false;
        Assert.True(page.Messages.IsRaised);        // the next page may have come already, so this one no longer decides
    }

    [Fact]
    public async Task While_loading_it_says_what_for_and_does_not_start_again()
    {
        var (go, visits) = (new TaskCompletionSource(), 0);
        using var page = new TestPage(async sink =>
        {
            visits++;
            sink.ShowWaiting("Reading things…");
            await go.Task;
        });
        var loading = page.Model.LoadAsync();
        await page.Model.LoadAsync();
        Assert.Equal((1, "Reading things…"), (visits, page.Model.WaitingFor));
        go.SetResult();
        await loading;
        Assert.Equal("", page.Model.WaitingFor);
        Assert.Equal(new Placeholder(Glyphs.Check, "No things found."), page.Model.Placeholder);
    }

    [Fact]
    public async Task An_empty_list_says_so_again_after_a_search()
    {
        using var page = await TestPage.WithAsync(() => []);
        page.Model.SearchText = "a";
        Assert.Equal(new Placeholder(Glyphs.Search, "Nothing matches \"a\"."), page.Model.Placeholder);
        page.Model.SearchText = "";
        Assert.Equal(new Placeholder(Glyphs.Check, "No things found."), page.Model.Placeholder);
    }

    [Fact]
    public async Task A_list_that_cannot_be_read_says_why()
    {
        using var page = new TestPage(sink =>
        {
            sink.ShowWaiting("Reading things…");
            throw new InvalidOperationException("winget is missing.");
        });
        await page.Model.LoadAsync();
        Assert.Equal(new Placeholder(Glyphs.Error, "This list could not be loaded. winget is missing."), page.Model.Placeholder);
        Assert.Equal("", page.Model.WaitingFor);

        page.Model.SearchText = "x";
        page.Model.SearchText = "";
        Assert.Equal(Glyphs.Error, page.Model.Placeholder!.Glyph);      // searching does not make it an empty list
    }

    [Fact]
    public async Task Before_a_change_the_dialog_names_every_row()
    {
        using var page = await TestPage.WithAsync(() => [Thing("a"), Thing("b"), Thing("c")], agrees: false);
        (page["a"].State, page["b"].Meta) = ("Automatic → Manual", "5 MB");
        page.Model.Toggle(page["a"]);
        page.Model.Toggle(page["b"]);
        await page.Model.ChangeSelectedAsync();

        var question = Assert.Single(page.Dialog.Asked);
        Assert.Equal(("Change 2 things?", "This can be undone.", "Change"), (question.Title, question.Text, question.Button));
        Assert.Equal([("a", "Automatic → Manual"), ("b", "5 MB")], question.Lines.Select(l => (l.Title, l.Detail)));
        Assert.Equal((true, Phase.None), (page["a"].IsSelected, page["a"].Phase));       // the user said no, so nothing has changed
    }

    [Fact]
    public async Task While_a_change_runs_nothing_can_be_selected_and_the_bar_is_gone()
    {
        using var page = await TestPage.WithAsync(() => [Thing("a"), Thing("b")]);
        var (first, second) = (page["a"], page["b"]);
        page.Model.Toggle(first);
        var during = (IsFree: true, ShowsBar: true, Phase: Phase.None);
        page.OnStep = () =>
        {
            page.Model.Toggle(second);
            during = (second.IsFree, page.Model.ShowsBar, first.Phase);
        };
        await page.Model.ChangeSelectedAsync();
        Assert.Equal((false, false, Phase.Working), during);
        Assert.False(second.IsSelected);
        Assert.Equal((Phase.Done, "Done", Tone.Good), (first.Phase, first.State, first.Tone));
        Assert.True(page["b"].IsFree);
        Assert.NotSame(first, page["a"]);       // the list was read again
        Assert.Equal(Phase.None, page["a"].Phase);
    }

    [Fact]
    public async Task A_change_during_a_long_read_makes_the_list_read_again()
    {
        // Asking Windows Update can take longer than installing a program that is in the list already.
        var (windowsUpdate, visits) = (new TaskCompletionSource(), 0);
        using var page = new TestPage(async sink =>
        {
            visits++;
            sink.ShowRows("quick", visits == 1 ? [Thing("a")] : []);
            await windowsUpdate.Task;
        });
        var loading = page.Model.LoadAsync();
        page.Model.Toggle(page["a"]);
        await page.Model.ChangeSelectedAsync();
        Assert.False(page.Model.ShowsBar);
        page.Model.Toggle(page["a"]);
        Assert.False(page["a"].IsSelected);         // it is done, so it cannot be done again

        windowsUpdate.SetResult();
        await loading;
        Assert.Equal(2, visits);
        Assert.True(page[FakeList.First].IsEmpty);
    }

    [Fact]
    public async Task What_did_not_work_tells_why_when_the_list_is_read_again()
    {
        using var page = await TestPage.WithAsync(() => [Thing("good"), Thing("bad", failure: "It is running.")]);
        foreach (var title in new[] { "good", "bad" }) page.Model.Toggle(page[title]);
        await page.Model.ChangeSelectedAsync();
        Assert.Equal("Did not work last time. It is running.", page["bad"].Problem);
        Assert.Equal("", page["good"].Problem);
    }

    [Fact]
    public async Task One_reason_for_everything_is_left_to_the_message()
    {
        using var page = await TestPage.WithAsync(() => [Thing("a", failure: "Not approved."), Thing("b", failure: "Not approved.")]);
        foreach (var title in new[] { "a", "b" }) page.Model.Toggle(page[title]);
        await page.Model.ChangeSelectedAsync();
        Assert.Equal(("", ""), (page["a"].Problem, page["b"].Problem));
        Assert.Equal("Not approved.", page.Messages.Text);
    }
}
