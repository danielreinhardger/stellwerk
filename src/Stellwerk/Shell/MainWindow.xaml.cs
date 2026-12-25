using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Stellwerk.Common;

namespace Stellwerk.Shell;

/// <summary>What the window shows around the pages.</summary>
public sealed record ShellModel(Navigation Navigation, MessageBar Messages, Dialog Dialog, ActivityLog Log);

/// <summary>The frame around the pages: menu, page, message and dialog, and the keys that work everywhere.</summary>
public partial class MainWindow : Window
{
    const double WideMenu = 236, NarrowMenu = 48, NarrowBelow = 860;
    /// <summary>A maximised window reaches past the edge of the screen.</summary>
    static readonly Thickness MaximisedMargin = new(7);

    readonly ShellModel _shell;

    public MainWindow(ShellModel shell)
    {
        InitializeComponent();
        DataContext = _shell = shell;
        shell.Navigation.PropertyChanged += (_, _) => ShowPage();
        SizeChanged += (_, _) => Menu.Width = ActualWidth < NarrowBelow ? NarrowMenu : WideMenu;
        StateChanged += (_, _) => Root.Margin = WindowState == WindowState.Maximized ? MaximisedMargin : default;
    }

    async void ShowPage()
    {
        if (_shell.Navigation.Selected is not { } item) return;
        Host.Content = item.Page.View;
        Motion.Play(Slide, TranslateTransform.YProperty, 28, 0, 260);
        Motion.Play(Host, OpacityProperty, 0, 1, 180);
        await item.VisitAsync();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        e.Handled |= _shell.Dialog.Question is null ? HandlePageKey(e.Key) : HandleDialogKey(e.Key);
    }

    bool HandleDialogKey(Key key)
    {
        if (key != Key.Escape) return false;
        _shell.Dialog.Answer(false);
        return true;
    }

    bool HandlePageKey(Key key)
    {
        if (key == Key.F5)
        {
            _ = _shell.Navigation.Selected?.Page.Model.LoadAsync();
            return true;
        }
        if (Keyboard.Modifiers != ModifierKeys.Control) return false;
        var number = key - Key.D1;
        if (number >= 0 && number < _shell.Navigation.Items.Count)
        {
            _shell.Navigation.Selected = _shell.Navigation.Items[number];
            return true;
        }
        if (key != Key.F || Host.Content is not ISearchable page) return false;
        page.FocusSearch();
        return true;
    }

    protected override async void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!_shell.Messages.IsBusy) return;
        e.Cancel = true;
        var question = new Question("Close while Stellwerk is working?",
            "What Windows asked you to approve goes on in the background. Any other step would stay unfinished. "
            + "All of it is recorded and can be undone.", "Close anyway", []);
        if (await _shell.Dialog.AskAsync(question)) Application.Current.Shutdown();
    }
}
