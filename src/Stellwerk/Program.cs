using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Stellwerk.Common;
using Stellwerk.Core;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Common;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Running;
using Stellwerk.Dev;
using Stellwerk.Shell;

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
            if (arguments is [ElevatedHelper.Switch or StopRequest.SetupSwitch or Removal.Switch, ..]) CleanEnvironment.Use();
            if (RunWithoutWindow(arguments) is { } result) return result;
            if (Account.HasExtraRights) return Refuse();
        }
        catch (Exception) { return Failed; }        // whoever started this only sees the number
        if (!AppRuntime.GetReady()) return Failed;
        OpenWindow();
        return Finished;
    }

    static void OpenWindow()
    {
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(_ =>
        {
            var thread = new WindowThread(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(thread);
            new App(thread);
        });
    }

    /// <summary>
    /// The window starts programs, reads files and follows links that any program of the user can change. With administrator rights, each
    /// of them would get those rights as well.
    /// </summary>
    static int Refuse()
    {
        if (Environment.UserInteractive)
        {
            MessageBox.Tell("Stellwerk was started with administrator rights. Open it without them, for example from the Start menu. "
                + "Windows asks for your approval when a change needs them.");
        }
        return Failed;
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
                AfterStart.Renew(Environment.ProcessPath!);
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
    static bool MayRemove() => QuestionBeforeRemoval() is not { } question || MessageBox.Ask(question);

    /// <summary>Other users can put anything into their own records, and must not be able to keep Stellwerk on this PC with that.</summary>
    static string? QuestionBeforeRemoval()
    {
        try { return Removal.Question(Removal.RecordsOfEveryone()); }
        catch (Exception) { return Removal.QuestionWhenUnknown; }
    }
}
