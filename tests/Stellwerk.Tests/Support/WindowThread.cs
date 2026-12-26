using System.Runtime.ExceptionServices;

namespace Stellwerk.Tests.Support;

/// <summary>Real controls only work on a thread like that of the window.</summary>
static class WindowThread
{
    public static void Run(Action test)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try { test(); }
            catch (Exception e) { failure = ExceptionDispatchInfo.Capture(e); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure?.Throw();
    }
}
