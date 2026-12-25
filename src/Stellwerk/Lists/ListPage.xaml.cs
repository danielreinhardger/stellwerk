using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Stellwerk.Common;
using Stellwerk.Shell;

namespace Stellwerk.Lists;

public partial class ListPage : UserControl, ISearchable
{
    readonly ListModel _model;

    public ListPage(ListModel model)
    {
        InitializeComponent();
        DataContext = _model = model;
        model.PropertyChanged += OnModelChanged;
        IsVisibleChanged += (_, _) => model.IsVisible = IsVisible;
    }

    public void FocusSearch() => Search.Focus();

    void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ListModel.ShowsBar) && _model.ShowsBar) Motion.Play(Rise, TranslateTransform.YProperty, 40, 0, 180);
    }

    void OnRowClick(object sender, MouseButtonEventArgs e) => _model.Toggle((Row)((FrameworkElement)sender).DataContext);
    void OnDetailsClick(object sender, MouseButtonEventArgs e) => e.Handled = true;     // selecting text there does not select the row
    void OnNotice(object sender, RoutedEventArgs e) => _model.Notice?.Open();
    void OnRecommend(object sender, RoutedEventArgs e) => _model.SelectRecommended();
    void OnClear(object sender, RoutedEventArgs e) => _model.ClearSelection();
    async void OnRefresh(object sender, RoutedEventArgs e) => await _model.LoadAsync();
    async void OnChange(object sender, RoutedEventArgs e) => await _model.ChangeSelectedAsync();
}
