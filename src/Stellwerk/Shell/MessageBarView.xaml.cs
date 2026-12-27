using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Stellwerk.Common;

namespace Stellwerk.Shell;

/// <summary>The message at the bottom of the window. Its details are a list of what became of each thing, or the log.</summary>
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

    /// <summary>The same for every message, so that nothing jumps. Only the lines of the log are long.</summary>
    internal static double WidthFor(MessageDetails details) => AreLog(details) ? 680 : 480;
    internal static bool AreResults(MessageDetails details) => details == MessageDetails.Results;
    internal static bool AreLog(MessageDetails details) => details == MessageDetails.Log;

    /// <summary>With results, the log is one click further.</summary>
    internal static Visibility HasOther(MessageDetails details, IReadOnlyList<Outcome> results) =>
        Show.When(details != MessageDetails.None && results.Count > 0);
    internal static string NameOfOther(MessageDetails details) => AreLog(details) ? "Show the results" : "Show the log";

    /// <summary>What brought little still shows as a dot, and what brought nothing does not.</summary>
    internal static double LengthOf(double share) => share > 0 ? Math.Max(3, 64 * share) : 0;

    internal static string SymbolOf(Tone tone) => tone switch
    {
        Tone.Good => Glyphs.Check,
        Tone.Warn => Glyphs.Warning,
        Tone.Bad => Glyphs.Error,
        _ => Glyphs.Info,
    };

    /// <summary>Screen readers only speak by themselves when a text changes, and not when it appears.</summary>
    void OnShown(object sender, RoutedEventArgs e) => FrameworkElementAutomationPeer.CreatePeerForElement(TitleText)
        .RaiseNotificationEvent(AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.ImportantMostRecent,
            $"{Messages!.Title}. {Messages.Text}", "Message");

    void OnLogOpened(object sender, RoutedEventArgs e)
    {
        if (Log!.Lines.Count > 0) Lines.ScrollIntoView(Log.Lines[^1]);
    }

    void OnOtherDetails(object sender, RoutedEventArgs e) => Messages!.PrefersLog = !Messages.PrefersLog;
    void OnClose(object sender, RoutedEventArgs e) => Messages!.IsOpen = false;
    void OnAction(object sender, RoutedEventArgs e) => Messages!.RunAction();
}
