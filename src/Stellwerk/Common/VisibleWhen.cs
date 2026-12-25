using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Stellwerk.Common;

/// <summary>
/// Shows an element only while a value is there: not null, false, zero or "". With <see cref="Missing"/> it is the other way round.
/// </summary>
public sealed class VisibleWhen : IValueConverter
{
    public bool Missing { get; set; }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is null or false or "" or 0 == Missing ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
