using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Stellwerk.Common;
using Stellwerk.Shell;

namespace Stellwerk.History;

public sealed partial class HistoryPage : UserControl, IScrollable
{
    readonly HistoryModel _model;

    public HistoryPage(HistoryModel model)
    {
        _model = model;
        InitializeComponent();
    }

    ScrollViewer IScrollable.Scroller => Scroller;

    internal static string NameOfUndo(string title) => $"Undo {title}";

    async void OnUndo(object sender, RoutedEventArgs e) => await _model.UndoAsync(sender.Entry<HistoryEntry>());
}
