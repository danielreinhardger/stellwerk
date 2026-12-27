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
        Offer(Level, Noid.PrivacyModes, model.PrivacyLevel);
        Offer(Dns, Noid.DnsProviders, model.DnsProvider);
    }

    ScrollViewer IScrollable.Scroller => Scroller;

    static void Offer(ComboBox box, IReadOnlyList<string> choices, string chosen)
    {
        box.ItemsSource = Show.List(choices);
        box.SelectedIndex = choices.TakeWhile(choice => choice != chosen).Count();
    }

    void OnLevel(object sender, SelectionChangedEventArgs e) => _model.PrivacyLevel = Noid.PrivacyModes[Level.SelectedIndex];
    void OnDns(object sender, SelectionChangedEventArgs e) => _model.DnsProvider = Noid.DnsProviders[Dns.SelectedIndex];

    internal static string NameOfTurnOff(string title) => $"Turn off {title}";

    void OnCredit(object sender, RoutedEventArgs e) => Launcher.Open(Noid.HomePage);
    async void OnTurnOff(object sender, RoutedEventArgs e) => await _model.Topics.TurnOffAsync(sender.Entry<TopicCard>());
    async void OnCheck(object sender, RoutedEventArgs e) => await _model.CheckAsync();
    async void OnPreview(object sender, RoutedEventArgs e) => await _model.PreviewAsync();
    async void OnApply(object sender, RoutedEventArgs e) => await _model.ApplyAsync();

    /// <summary>The whole card works as the switch.</summary>
    void OnModulePressed(object? sender, EventArgs e)
    {
        var module = sender!.Entry<PrivacyModule>();
        module.IsSelected = !module.IsSelected;
    }
}
