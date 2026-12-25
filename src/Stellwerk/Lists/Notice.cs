using Stellwerk.Common;

namespace Stellwerk.Lists;

/// <summary>Something to know before looking at the list, with a button that leads to the right page of Windows Settings.</summary>
/// <param name="Address">An "ms-settings:" link.</param>
public sealed record Notice(string Title, string Text, Tone Tone, string ButtonText, string Address)
{
    public void Open() => Launcher.Open(Address);
}
