using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;

namespace Stellwerk.Shell;

/// <summary>
/// The message at the bottom of the window, with the log below "Details". Its DataContext is the <see cref="ShellModel"/>.
/// </summary>
public partial class MessageBarView : Grid
{
    public MessageBarView()
    {
        InitializeComponent();
        ((INotifyCollectionChanged)LogLines.Items).CollectionChanged += (_, _) => ScrollLogToEnd();
    }

    MessageBar Messages => ((ShellModel)DataContext).Messages;

    void ScrollLogToEnd()
    {
        if (LogLines.IsVisible && LogLines.Items.Count > 0) LogLines.ScrollIntoView(LogLines.Items[^1]);
    }

    void OnClose(object sender, RoutedEventArgs e) => Messages.IsOpen = false;
    void OnAction(object sender, RoutedEventArgs e) => Messages.RunAction();
}
