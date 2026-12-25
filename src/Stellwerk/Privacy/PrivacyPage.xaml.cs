using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Stellwerk.Common;
using Stellwerk.Core.Privacy;

namespace Stellwerk.Privacy;

public partial class PrivacyPage : UserControl
{
    readonly PrivacyModel _model;

    public PrivacyPage(PrivacyModel model)
    {
        InitializeComponent();
        DataContext = _model = model;
    }

    void OnCredit(object sender, RoutedEventArgs e) => Launcher.Open(Noid.HomePage);
    async void OnCheck(object sender, RoutedEventArgs e) => await _model.CheckAsync();
    async void OnPreview(object sender, RoutedEventArgs e) => await _model.PreviewAsync();
    async void OnApply(object sender, RoutedEventArgs e) => await _model.ApplyAsync();

    /// <summary>The whole card works as the switch.</summary>
    void OnModuleClick(object sender, MouseButtonEventArgs e)
    {
        var module = (PrivacyModule)((FrameworkElement)sender).DataContext;
        module.IsSelected = !module.IsSelected;
    }
}
