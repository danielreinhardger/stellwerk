using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Stellwerk.Common;
using Windows.System;
using WinRT;
using WinRT.Interop;

namespace Stellwerk.Shell;

/// <summary>What the window shows around the pages.</summary>
public sealed record ShellModel(Navigation Navigation, MessageBar Messages, Dialog Dialog, ActivityLog Log);

/// <summary>The frame around the pages: menu, page, message and dialog, and the keys that work everywhere.</summary>
public sealed partial class MainWindow : Window
{
    const int WindowWidth = 1160, WindowHeight = 820, SmallestWidth = 620, SmallestHeight = 520;

    readonly ShellModel _shell;
    readonly DialogHost _dialogs;
    readonly Tidying _tidying = new();
    PageView? _shown;
    bool _mayClose;

    public MainWindow(ShellModel shell)
    {
        InitializeComponent();
        _shell = shell;
        _dialogs = new(shell.Dialog, Root);
        Messages.Follow(shell);
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(Bar);
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "stellwerk.ico"));
        PlaceOnScreen(WindowWidth, WindowHeight);
        LimitSize();
        // Another screen can have another scale.
        Root.Loaded += (_, _) => Root.XamlRoot.Changed += (_, _) => LimitSize();
        AddKeys();

        Menu.MenuItemsSource = Show.List(shell.Navigation.Items);
        shell.Navigation.PropertyChanged += OnNavigated;
        AppWindow.Closing += OnClosing;
    }

    /// <summary>For pictures of the window. Otherwise it follows Windows.</summary>
    internal void Use(ElementTheme theme)
    {
        Root.RequestedTheme = theme;
        AppWindow.TitleBar.PreferredTheme = theme == ElementTheme.Dark ? TitleBarTheme.Dark : TitleBarTheme.Light;
    }

    /// <summary>In the middle of the screen. Sizes are as in the pages, so they grow with the scale that is set in Windows.</summary>
    internal void PlaceOnScreen(int width, int height)
    {
        var scale = Scale;
        var screen = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        var (w, h) = (Math.Min((int)(width * scale), screen.Width), Math.Min((int)(height * scale), screen.Height));
        AppWindow.MoveAndResize(new(screen.X + (screen.Width - w) / 2, screen.Y + (screen.Height - h) / 2, w, h));
    }

    /// <summary>With As, because the native program would otherwise leave this type out and see something else here.</summary>
    void LimitSize()
    {
        var frame = AppWindow.Presenter.As<OverlappedPresenter>();
        (frame.PreferredMinimumWidth, frame.PreferredMinimumHeight) = ((int)(SmallestWidth * Scale), (int)(SmallestHeight * Scale));
    }

    double Scale => GetDpiForWindow(WindowNative.GetWindowHandle(this)) / 96.0;

    [LibraryImport("user32.dll")] private static partial uint GetDpiForWindow(nint window);

    async void OnNavigated(object? sender, PropertyChangedEventArgs e)
    {
        if (_shell.Navigation.Selected is not { } item) return;
        Menu.SelectedItem = item;
        var movesFocus = HasOldFocus;
        _shell.Messages.IsRaised = false;       // the new page says so when it has a bar of its own
        Open(item.Page);
        if (movesFocus) (Menu.ContainerFromMenuItem(item) as Control)?.Focus(FocusState.Programmatic);
        _ = _tidying.TidyAsync();       // the page before
        await item.VisitAsync();
        _ = _tidying.TidyAsync();       // what loading this one took for a moment
    }

    void Open(PageView page)
    {
        if (_shown is { } last) last.Position = ((IScrollable)Host.Content).Scroller.VerticalOffset;
        _shown = page;
        var view = page.MakeView();
        view.Loaded += (_, _) =>
        {
            if (page.Position == 0) return;
            view.UpdateLayout();        // before that, there is nothing to scroll
            ((IScrollable)view).Scroller.ChangeView(null, page.Position, null, disableAnimation: true);
        };
        Host.Content = view;
    }

    /// <summary>
    /// True for whoever goes to another page by a key or a link. The focus is then on something that goes away with the page, or still on
    /// the entry of the page before.
    /// </summary>
    bool HasOldFocus
    {
        get
        {
            var element = Root.IsLoaded ? FocusManager.GetFocusedElement(Root.XamlRoot) as DependencyObject : null;
            while (element is not null && element != Host && element is not NavigationViewItem)
                element = VisualTreeHelper.GetParent(element);
            return element is not null;
        }
    }

    void OnSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs e)
    {
        if (e.SelectedItem is NavItem item) _shell.Navigation.Selected = item;
    }

    void OnPaneToggle(TitleBar sender, object e) => Menu.IsPaneOpen = !Menu.IsPaneOpen;

    /// <summary>A number, or a sign for anything else.</summary>
    internal static InfoBadge? Mark(string badge) =>
        badge == "" ? null
        : int.TryParse(badge, out var number) ? new() { Value = number }
        : new() { Style = (Style)Application.Current.Resources["CriticalIconInfoBadgeStyle"] };

    void AddKeys()
    {
        AddKey(VirtualKey.F5, VirtualKeyModifiers.None, () => _ = _shell.Navigation.Selected?.Page.Model.LoadAsync());
        AddKey(VirtualKey.F, VirtualKeyModifiers.Control, () => (Host.Content as ISearchable)?.FocusSearch());
        for (var n = 0; n < _shell.Navigation.Items.Count; n++)
        {
            var page = _shell.Navigation.Items[n];
            AddKey(VirtualKey.Number1 + n, VirtualKeyModifiers.Control, () => _shell.Navigation.Selected = page);
        }
    }

    void AddKey(VirtualKey key, VirtualKeyModifiers modifiers, Action action)
    {
        var accelerator = new KeyboardAccelerator { Key = key, Modifiers = modifiers };
        accelerator.Invoked += (_, e) =>
        {
            e.Handled = true;
            if (_shell.Dialog.Question is null) action();
        };
        Root.KeyboardAccelerators.Add(accelerator);
    }

    async void OnClosing(AppWindow sender, AppWindowClosingEventArgs e)
    {
        if (_mayClose || !_shell.Messages.IsBusy) return;
        e.Cancel = true;
        var question = new Question("Close while Stellwerk is working?",
            "What Windows asked you to approve goes on in the background. Any other step would stay unfinished. "
            + "All of it is recorded and can be undone.", "Close anyway", []);
        _mayClose = await _shell.Dialog.AskAsync(question);
        if (_mayClose) Close();
    }
}
