using System.Windows;
using Stellwerk.Core;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Common;
using Stellwerk.Core.Running;
using Stellwerk.Dev;

namespace Stellwerk;

/// <summary>The helper and the scheduled tasks need no window, so they never load the interface.</summary>
public static class Program
{
    const int Finished = 0, Failed = 1;

    [STAThread]
    public static int Main(string[] arguments)
    {
        try
        {
            if (RunWithoutWindow(arguments) is { } result) return result;
        }
        catch (Exception) { return Failed; }        // whoever started this only sees the number
        var app = new App();
        app.InitializeComponent();
        return app.Run();
    }

    /// <summary>
    /// Null when these arguments ask for the window. Anything unexpected ends the program instead: any user may start the task for
    /// "stop on request" with an argument of their choice, and the window must never open with the rights of that task.
    /// </summary>
    internal static int? RunWithoutWindow(string[] arguments)
    {
        switch (arguments)
        {
            case [] or [Screenshots.Switch, ..]:
                return null;
            case [ElevatedHelper.Switch, var direction, var plan, var checksum]:
                return ElevatedHelper.Run(Enum.Parse<Direction>(direction), plan, checksum, Operations.All);
            case [StopRequest.Switch, var services]:
                StopRequest.Handle(services);
                return Finished;
            case [StopRequest.SetupSwitch]:
                StopRequest.Register(Environment.ProcessPath!);
                return Finished;
            case [Removal.AskSwitch]:
                return MayRemove() ? Finished : Failed;
            case [Removal.Switch]:
                Removal.Run();
                return Finished;
            case [AfterStart.Switch]:
                AfterStart.RunAsync(DataFolder.Default).GetAwaiter().GetResult();
                return Finished;
            case [AutoStop.Switch]:
                AutoStop.Check();
                return Finished;
            default:
                return Failed;
        }
    }

    /// <summary>The installer has no window of ours to ask in, so this one stands alone, in front of the others.</summary>
    static bool MayRemove() =>
        Removal.Question(Removal.RecordsOfEveryone()) is not { } question
        || MessageBox.Show(question, "Stellwerk", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No,
            MessageBoxOptions.DefaultDesktopOnly) == MessageBoxResult.Yes;
}
