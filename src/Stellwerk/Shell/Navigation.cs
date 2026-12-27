using Microsoft.UI.Xaml.Controls;
using Stellwerk.Common;

namespace Stellwerk.Shell;

public enum PageId { Home, Services, Apps, Updates, Settings, Privacy, History }

/// <summary>What a page shows and does, without any controls.</summary>
public interface IPage
{
    /// <summary>Called when the page is visited, and on F5.</summary>
    Task LoadAsync();

    /// <summary>
    /// Told by the navigation when someone comes and goes, for models that need to know. A view tells late that it is gone, and the next
    /// one of the same page may be there by then.
    /// </summary>
    bool IsVisible { set { } }
}

/// <summary>A view of a page, which scrolls as a whole.</summary>
public interface IScrollable
{
    ScrollViewer Scroller { get; }
}

/// <summary>A view with a search box, which Ctrl+F goes to.</summary>
public interface ISearchable
{
    void FocusSearch();
}

/// <summary>What pages may do with other pages.</summary>
public interface INavigator
{
    void Go(PageId page);
    /// <summary>Reads again what the page on screen shows.</summary>
    Task ReloadAsync();
    /// <summary>A small mark on the entry in the menu. "" removes it.</summary>
    void SetBadge(PageId page, string text);
}

/// <summary>
/// A page and how to draw it. The model stays, but every visit gets a new view, which is there in about 10 ms. Views that were kept
/// took 40 MB together.
/// </summary>
public sealed class PageView(IPage model, Func<UserControl> makeView)
{
    public IPage Model => model;
    /// <summary>How far down someone was when they left.</summary>
    public double Position { get; set; }

    public UserControl MakeView() => makeView();
}

/// <summary>One entry of the menu. The page behind it is only made when someone goes there.</summary>
/// <param name="loadsOnce">For pages that take a while: they load at the first visit and then only on request.</param>
public sealed partial class NavItem(PageId id, string title, string glyph, Func<PageView> create, bool loadsOnce = false) : Observable
{
    readonly Lazy<PageView> _page = new(create);
    string _badge = "";
    bool _wasLoaded;

    public PageId Id => id;
    public string Title => title;
    public string Glyph => glyph;
    public PageView Page => _page.Value;
    public string Badge { get => _badge; set => Set(ref _badge, value); }

    public Task VisitAsync()
    {
        if (loadsOnce && _wasLoaded) return Task.CompletedTask;
        _wasLoaded = true;
        return Page.Model.LoadAsync();
    }

    /// <summary>What a screen reader and the keyboard search in the menu use.</summary>
    public override string ToString() => title;
}

public sealed partial class Navigation : Observable, INavigator
{
    NavItem? _selected;

    /// <summary>Set once, right after the pages know this object.</summary>
    public IReadOnlyList<NavItem> Items { get; set; } = [];
    public NavItem? Selected
    {
        get => _selected;
        set
        {
            if (value == _selected) return;
            if (_selected is { } last) last.Page.Model.IsVisible = false;
            Set(ref _selected, value);
            if (value is not null) value.Page.Model.IsVisible = true;
        }
    }

    public void Go(PageId page) => Selected = Item(page);
    public Task ReloadAsync() => Selected?.Page.Model.LoadAsync() ?? Task.CompletedTask;
    public void SetBadge(PageId page, string text) => Item(page).Badge = text;

    NavItem Item(PageId page) => Items.Single(i => i.Id == page);
}
