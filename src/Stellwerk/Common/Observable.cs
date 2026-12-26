using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Stellwerk.Common;

/// <summary>Tells the window when a property changes. Lists may only change on the window's thread, single properties on any.</summary>
public abstract partial class Observable : INotifyPropertyChanged
{
    /// <summary>The window only listens on its own thread. Null in tests, where nothing listens.</summary>
    public static IUiThread? Window { get; set; }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>False when the value was the same already.</summary>
    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? property = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        Raise(property);
        return true;
    }

    protected void Raise([CallerMemberName] string? property = null)
    {
        // Who listens is only asked when it is told. Until then, a card can show another row already, and must not hear of this one.
        if (Window is { IsHere: false } window) window.Post(() => PropertyChanged?.Invoke(this, new(property)));
        else PropertyChanged?.Invoke(this, new(property));
    }
}
