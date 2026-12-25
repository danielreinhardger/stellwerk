using System.Windows;
using System.Windows.Controls;

namespace Stellwerk.History;

public partial class HistoryPage : UserControl
{
    readonly HistoryModel _model;

    public HistoryPage(HistoryModel model)
    {
        InitializeComponent();
        DataContext = _model = model;
        IsVisibleChanged += (_, _) => model.IsVisible = IsVisible;
    }

    async void OnUndo(object sender, RoutedEventArgs e) => await _model.UndoAsync((HistoryEntry)((FrameworkElement)sender).DataContext);
}
