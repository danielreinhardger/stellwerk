using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Stellwerk.Common;
using Stellwerk.Shell;

namespace Stellwerk.Lists;

public sealed partial class ListPage : UserControl, ISearchable
{
    readonly ListModel _model;

    public ListPage(ListModel model)
    {
        _model = model;
        InitializeComponent();
        OrderBox.ItemsSource = Show.List(model.Orders.Select(order => order.Name));
        OrderBox.SelectedIndex = 0;
        Loaded += (_, _) => model.IsVisible = true;
        Unloaded += (_, _) => model.IsVisible = IsLoaded;       // this comes late when someone is back already
    }

    public void FocusSearch() => Search.Focus(FocusState.Keyboard);

    internal static bool IsThere(object? thing) => thing is not null;
    internal static bool IsText(string text) => text != "";
    internal static object? Filled(IReadOnlyList<GroupView> groups) => Show.List(groups.Where(group => !group.IsEmpty));

    internal static bool StandsOut(bool isSelected, Phase phase) => phase == Phase.Working || isSelected && phase == Phase.None;
    internal static Visibility OffersChoice(bool canSelect, Phase phase) =>
        canSelect && phase == Phase.None ? Visibility.Visible : Visibility.Collapsed;
    internal static bool HasPhase(Phase phase) => phase != Phase.None;
    internal static bool IsWorking(Phase phase) => phase == Phase.Working;
    internal static string Symbol(Phase phase) => phase switch
    {
        Phase.Waiting => Glyphs.Clock,
        Phase.Done => Glyphs.Check,
        Phase.Failed => Glyphs.Error,
        _ => "",
    };

    void OnRowPressed(object? sender, EventArgs e) => _model.Toggle(sender!.Entry<Row>());

    /// <summary>The box shows what the model says, also when the model says no.</summary>
    void OnChoice(object sender, RoutedEventArgs e)
    {
        var row = sender.Entry<Row>();
        _model.Toggle(row);
        ((CheckBox)sender).IsChecked = row.IsSelected;
    }

    void OnOrder(object sender, SelectionChangedEventArgs e) => _model.Order = _model.Orders[OrderBox.SelectedIndex];
    void OnNotice(object sender, RoutedEventArgs e) => _model.Notice?.Open();
    void OnRecommend(object sender, RoutedEventArgs e) => _model.SelectRecommended();
    void OnClear(object sender, RoutedEventArgs e) => _model.ClearSelection();
    async void OnRefresh(object sender, RoutedEventArgs e) => await _model.LoadAsync();
    async void OnChange(object sender, RoutedEventArgs e) => await _model.ChangeSelectedAsync();
}

/// <summary>Groups that need no attention fold.</summary>
public sealed partial class GroupTemplates : DataTemplateSelector
{
    public DataTemplate? Open { get; set; }
    public DataTemplate? Folded { get; set; }

    protected override DataTemplate? SelectTemplateCore(object item) => item is GroupView { Folds: true } ? Folded : Open;
    protected override DataTemplate? SelectTemplateCore(object item, DependencyObject container) => SelectTemplateCore(item);
}
