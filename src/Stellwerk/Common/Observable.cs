using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Stellwerk.Common;

/// <summary>Tells the window when a property changes. Lists may only change on the window's thread, single properties on any.</summary>
public abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>False when the value was the same already.</summary>
    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? property = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        Raise(property);
        return true;
    }

    protected void Raise([CallerMemberName] string? property = null) => PropertyChanged?.Invoke(this, new(property));
}
