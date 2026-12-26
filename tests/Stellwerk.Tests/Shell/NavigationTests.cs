using Stellwerk.Shell;

namespace Stellwerk.Tests.Shell;

public class NavigationTests
{
    sealed class CountingPage : IPage
    {
        public int Loads { get; private set; }
        public List<bool> Visible { get; } = [];
        public bool IsVisible { set => Visible.Add(value); }

        public Task LoadAsync()
        {
            Loads++;
            return Task.CompletedTask;
        }
    }

    readonly CountingPage _page = new();
    int _made;

    /// <summary>The view stays away, because nothing here looks at it.</summary>
    NavItem Item(PageId id, bool loadsOnce = false) => new(id, id.ToString(), "", () =>
    {
        _made++;
        return new(_page, null!);
    }, loadsOnce);

    [Fact]
    public async Task A_page_is_made_at_the_first_visit_and_loads_at_every_one()
    {
        var item = Item(PageId.Services);
        Assert.Equal(0, _made);
        await item.VisitAsync();
        await item.VisitAsync();
        Assert.Equal((1, 2), (_made, _page.Loads));
    }

    [Fact]
    public async Task A_slow_page_loads_once_and_then_only_on_request()
    {
        var item = Item(PageId.Updates, loadsOnce: true);
        await item.VisitAsync();
        await item.VisitAsync();
        Assert.Equal(1, _page.Loads);
        await item.Page.Model.LoadAsync();
        Assert.Equal(2, _page.Loads);
    }

    [Fact]
    public void Going_somewhere_selects_that_entry()
    {
        var navigation = new Navigation { Items = [Item(PageId.Home), Item(PageId.History)] };
        var changes = 0;
        navigation.PropertyChanged += (_, _) => changes++;
        navigation.Go(PageId.History);
        navigation.Go(PageId.History);
        Assert.Equal((PageId.History, 1), (navigation.Selected?.Id, changes));
    }

    /// <summary>The view of a page tells late that it is gone, and by then someone may be back already.</summary>
    [Fact]
    public void A_page_knows_whether_it_is_on_screen()
    {
        var (home, history) = (new CountingPage(), new CountingPage());
        var navigation = new Navigation
        {
            Items = [new(PageId.Home, "", "", () => new(home, null!)), new(PageId.History, "", "", () => new(history, null!))],
        };
        navigation.PropertyChanged += (_, _) => Assert.DoesNotContain(true, history.Visible);     // only once it is really there
        navigation.Go(PageId.Home);
        navigation.Go(PageId.History);
        navigation.Go(PageId.History);
        Assert.Equal([true, false], home.Visible);
        Assert.Equal([true], history.Visible);
    }

    [Fact]
    public void A_badge_shows_on_its_own_entry_only()
    {
        var navigation = new Navigation { Items = [Item(PageId.Home), Item(PageId.Updates)] };
        navigation.SetBadge(PageId.Updates, "3");
        Assert.Equal(["", "3"], navigation.Items.Select(i => i.Badge));
        navigation.SetBadge(PageId.Updates, "");
        Assert.Equal(["", ""], navigation.Items.Select(i => i.Badge));
        Assert.Equal(0, _made);
    }
}
