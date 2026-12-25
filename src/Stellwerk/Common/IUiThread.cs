using System.Windows.Threading;

namespace Stellwerk.Common;

/// <summary>Hands work to the thread that draws the window. Tests run it at once instead.</summary>
public interface IUiThread
{
    /// <summary>Returns at once. Everything posted runs in the same order.</summary>
    void Post(Action action);
}

public sealed class DispatcherThread(Dispatcher dispatcher) : IUiThread
{
    public void Post(Action action) => dispatcher.BeginInvoke(action);
}
