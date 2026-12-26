using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Stellwerk.Common;

namespace Stellwerk.History;

public sealed partial class HistoryPage : UserControl
{
    readonly HistoryModel _model;

    public HistoryPage(HistoryModel model)
    {
        _model = model;
        InitializeComponent();
        Loaded += (_, _) => model.IsVisible = true;
        Unloaded += (_, _) => model.IsVisible = IsLoaded;       // this comes late when someone is back already
    }

    internal static string NameOfUndo(string title) => $"Undo {title}";

    async void OnUndo(object sender, RoutedEventArgs e) => await _model.UndoAsync(sender.Entry<HistoryEntry>());
}
