using Stellwerk.Common;

namespace Stellwerk.Lists;

/// <summary>Something to know before looking at the list, with a button that leads to the right page of Windows Settings.</summary>
/// <param name="Address">An "ms-settings:" link.</param>
public sealed record Notice(string Title, string Text, Tone Tone, string ButtonText, string Address)
{
    public string Title { get; } = Title;
    public string Text { get; } = Text;
    public Tone Tone { get; } = Tone;
    public string ButtonText { get; } = ButtonText;
    public string Address { get; } = Address;

    public void Open() => Launcher.Open(Address);
}
