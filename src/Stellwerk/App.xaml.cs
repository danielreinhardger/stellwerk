using System.Windows;
using Stellwerk.Common;
using Stellwerk.Core;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Common;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Running;
using Stellwerk.Core.Updates;
using Stellwerk.Details;
using Stellwerk.Dev;
using Stellwerk.History;
using Stellwerk.Home;
using Stellwerk.Lists;
using Stellwerk.Privacy;
using Stellwerk.Shell;

namespace Stellwerk;

/// <summary>Puts the parts together. No other place creates them, so every dependency can be seen here.</summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var ui = new DispatcherThread(Dispatcher);
        var (log, messages, dialog, navigation) = (new ActivityLog(ui), new MessageBar(), new Dialog(), new Navigation());
        DispatcherUnhandledException += (_, failure) =>
        {
            messages.Show(new("Something went wrong", failure.Exception.Message, Tone.Bad));
            failure.Handled = MainWindow is { IsLoaded: true };     // without a window nobody could read it, so the program has to end
        };

        navigation.Items = CreatePages(ui, log, messages, dialog, navigation);
        var shell = new ShellModel(navigation, messages, dialog, log);
        MainWindow = new MainWindow(shell);
        navigation.Go(PageId.Home);
        MainWindow.Show();
        Tidying.Follow(Dispatcher);
        if (e.Args is [Screenshots.Switch, var folder, .. var look]) _ = TakeScreenshotsAsync(MainWindow, shell, folder, look);
    }

    /// <param name="look">Light or Dark, then width and height. All of it can be left out.</param>
    async Task TakeScreenshotsAsync(Window window, ShellModel shell, string folder, string[] look)
    {
        if (look is [var theme, ..]) ThemeMode = new(theme);
        if (look is [_, var width, var height]) (window.Width, window.Height) = (int.Parse(width), int.Parse(height));
        await new Screenshots(window, shell, folder).TakeAsync();
        Shutdown();
    }

    static IReadOnlyList<NavItem> CreatePages(IUiThread ui, ActivityLog log, MessageBar messages, Dialog dialog, INavigator navigator)
    {
        var data = DataFolder.Default;
        var journal = new Journal(data.Journal);
        var usage = new UsageLog(data.UsageNotes);
        var isManaged = ManagedPc.IsManaged;
        var engine = new Engine(journal, Operations.All, new UacElevator(data.Plans));
        var worker = new Worker(engine, dialog, messages, log, ui);
        var windowsUpdate = new SharedWindowsUpdate();
        var services = new ServiceDetails(journal, usage);
        var apps = new AppDetails(journal);

        return
        [
            new(PageId.Home, "Home", Glyphs.Home, () =>
            {
                var stopper = new Stopper(new StopWithApproval(engine, new LogOnly(log)));
                var running = new RunningList(stopper.StopAsync, new RunningDetails(services, usage).Of, messages, dialog);
                var hints = new HintList(journal, windowsUpdate, dialog, navigator);
                var afterStart = new AfterStartSwitch(worker, new StartNotes(data));
                var model = new HomeModel(new PcWatch(usage, isManaged), running, afterStart, new AutoStopSwitch(worker), hints, navigator);
                return new(model, new HomePage(model));
            }),
            new(PageId.Services, "Services", Glyphs.Services, () => List(new ServiceList(journal, services, isManaged))),
            new(PageId.Apps, "Apps", Glyphs.Apps, () => List(new AppList(apps, isManaged)), loadsOnce: true),
            new(PageId.Updates, "Updates", Glyphs.Updates,
                () => List(new UpdateList(apps, windowsUpdate, isManaged: isManaged)), loadsOnce: true),
            new(PageId.Settings, "Windows settings", Glyphs.Settings,
                () => List(new SettingList(journal, new SettingDetails(journal), isManaged))),
            new(PageId.Privacy, "Privacy", Glyphs.Privacy, () =>
            {
                var model = new PrivacyModel(data.Cache, worker, log, isManaged);
                return new(model, new PrivacyPage(model));
            }),
            new(PageId.History, "History", Glyphs.History, () =>
            {
                var model = new HistoryModel(journal, worker);
                return new(model, new HistoryPage(model));
            }),
        ];

        PageView List(ListSource source)
        {
            var model = new ListModel(source, worker, messages);
            return new(model, new ListPage(model));
        }
    }
}
