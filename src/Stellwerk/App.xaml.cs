using Microsoft.UI.Xaml;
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
    readonly WindowThread _thread;
    readonly MessageBar _messages = new();
    readonly ActivityLog _log;
    MainWindow? _window;

    public App(WindowThread thread)
    {
        (_thread, _log) = (thread, new(thread));
        thread.Failed += Tell;
        UnhandledException += (_, failure) =>
        {
            Tell(failure.Exception);
            failure.Handled = true;
        };
        if (HasContrastColours) RequestedTheme = ApplicationTheme.Light;
        InitializeComponent();
    }

    static bool HasContrastColours => Environment.GetCommandLineArgs() is [_, Screenshots.Switch, _, ContrastColours.Look, ..];

    protected override void OnLaunched(LaunchActivatedEventArgs e)
    {
        if (HasContrastColours) ContrastColours.Use(Resources);
        Observable.Window = _thread;
        var (dialog, navigation) = (new Dialog(), new Navigation());
        navigation.Items = CreatePages(_thread, _log, _messages, dialog, navigation);
        var shell = new ShellModel(navigation, _messages, dialog, _log);
        var window = new MainWindow(shell);
        navigation.Go(PageId.Home);
        window.Activate();
        _window = window;
        if (Environment.GetCommandLineArgs() is [_, Screenshots.Switch, var folder, .. var look])
            TakeScreenshots(new(window, shell, folder), look);
    }

    static async void TakeScreenshots(Screenshots pictures, string[] look) => await pictures.TakeAsync(look);

    /// <summary>In the window. As long as there is none, in a message of its own, and then the program ends.</summary>
    void Tell(Exception failure)
    {
        if (_window is not null)
        {
            // Errors of WinUI often only say "Unspecified error". Where it was is a number, which the .pdb file of the same build explains.
            _log.Write($"ERROR 0x{failure.HResult:X8}: {failure.Message} {failure.StackTrace}");
            _messages.Show(new("Something went wrong", failure.Message, Tone.Bad));
            return;
        }
        MessageBox.Tell("Stellwerk could not open its window. " + failure.Message);
        Environment.Exit(1);
    }

    static IReadOnlyList<NavItem> CreatePages(IUiThread ui, ActivityLog log, MessageBar messages, Dialog dialog, INavigator navigator)
    {
        var data = DataFolder.Default;
        var journal = new Journal(data.Journal);
        var usage = new UsageLog(data.UsageNotes);
        var isManaged = ManagedPc.IsManaged;
        var watch = new PcWatch(usage, isManaged);
        watch.Begin();
        var engine = new Engine(journal, Operations.All, new UacElevator(data.Plans));
        var worker = new Worker(engine, dialog, messages, log, ui);
        worker.UndoneFromMessage += () => _ = navigator.ReloadAsync();
        var windowsUpdate = new SharedWindowsUpdate();
        var services = new ServiceDetails(journal, usage);
        var apps = new AppDetails(journal);

        return
        [
            new(PageId.Home, "Home", Glyphs.Home, () =>
            {
                var stopper = new Stopper(new StopWithApproval(engine, new LogOnly(log)));
                var running = new RunningList(stopper.StopAsync, new RunningDetails(services, usage).Of, messages, log, dialog);
                var hints = new HintList(journal, windowsUpdate, dialog, navigator);
                var afterStart = new AfterStartSwitch(worker, new StartNotes(data));
                var (printing, autoStop) = (new PrintSwitch(worker), new AutoStopSwitch(worker));
                var model = new HomeModel(watch, running, printing, afterStart, autoStop, hints, navigator);
                return new(model, () => new HomePage(model));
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
                return new(model, () => new PrivacyPage(model));
            }),
            new(PageId.History, "History", Glyphs.History, () =>
            {
                var model = new HistoryModel(journal, worker);
                return new(model, () => new HistoryPage(model));
            }),
        ];

        PageView List(ListSource source)
        {
            var model = new ListModel(source, worker, messages);
            return new(model, () => new ListPage(model));
        }
    }
}
