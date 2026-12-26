using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Stellwerk.Shell;

/// <summary>The message at the bottom of the window, with the log below "Details".</summary>
public sealed partial class MessageBarView : UserControl
{
    public MessageBarView() => InitializeComponent();

    MessageBar? Messages { get; set; }
    ActivityLog? Log { get; set; }

    public void Follow(ShellModel shell)
    {
        (Messages, Log) = (shell.Messages, shell.Log);
        Bindings.Update();
    }

    /// <summary>Above the bar that a list shows at the bottom.</summary>
    internal static Thickness Place(bool isRaised) => new(24, 0, 24, isRaised ? 88 : 20);

    void OnLogOpened(object sender, RoutedEventArgs e)
    {
        if (Log!.Lines.Count > 0) Lines.ScrollIntoView(Log.Lines[^1]);
    }

    void OnClose(InfoBar sender, object e) => Messages!.IsOpen = false;
    void OnAction(object sender, RoutedEventArgs e) => Messages!.RunAction();
}
