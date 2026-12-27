using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Stellwerk.Common;
using Stellwerk.Core.Privacy;
using Stellwerk.Shell;

namespace Stellwerk.Privacy;

public sealed partial class PrivacyPage : UserControl, IScrollable
{
    readonly PrivacyModel _model;

    public PrivacyPage(PrivacyModel model)
    {
        _model = model;
        InitializeComponent();
        Level.ItemsSource = Show.List(Noid.PrivacyModes);
        Dns.ItemsSource = Show.List(Noid.DnsProviders);
    }

    ScrollViewer IScrollable.Scroller => Scroller;

    internal static string NameOfTurnOff(string title) => $"Turn off {title}";

    void OnCredit(object sender, RoutedEventArgs e) => Launcher.Open(Noid.HomePage);
    async void OnTurnOff(object sender, RoutedEventArgs e) => await _model.Topics.TurnOffAsync(sender.Entry<TopicCard>());
    async void OnCheck(object sender, RoutedEventArgs e) => await _model.CheckAsync();
    async void OnPreview(object sender, RoutedEventArgs e) => await _model.PreviewAsync();
    async void OnApply(object sender, RoutedEventArgs e) => await _model.ApplyAsync();

    /// <summary>The whole card works as the switch. Where there is nothing to switch, the details say why.</summary>
    void OnModulePressed(object? sender, EventArgs e)
    {
        var module = sender!.Entry<PrivacyModule>();
        if (module.CanSwitch) module.IsSelected = !module.IsSelected;
        else module.Details!.IsOpen = !module.Details.IsOpen;
    }
}
