namespace Stellwerk.Common;

/// <summary>Hands work to the thread that draws the window. Tests run it at once instead.</summary>
public interface IUiThread
{
    /// <summary>Whether the caller is on that thread already.</summary>
    bool IsHere { get; }

    /// <summary>Returns at once. Everything posted runs in the same order.</summary>
    void Post(Action action);
}
