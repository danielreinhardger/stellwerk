using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;

namespace Stellwerk.Home;

public partial class HomePage : UserControl
{
    static readonly TimeSpan BetweenLooks = TimeSpan.FromSeconds(3);
    const double NarrowBelow = 800;

    readonly HomeModel _model;
    readonly DispatcherTimer _timer = new() { Interval = BetweenLooks };
    UniformGrid? _tiles;

    public HomePage(HomeModel model)
    {
        InitializeComponent();
        DataContext = _model = model;
        _timer.Tick += OnTick;
        IsVisibleChanged += (_, _) => FollowVisibility();
        SizeChanged += (_, _) => ArrangeTiles();
    }

    async void OnTick(object? sender, EventArgs e)
    {
        if (Window.GetWindow(this) is { WindowState: not WindowState.Minimized }) await _model.RefreshAsync();
    }

    void FollowVisibility()
    {
        _timer.IsEnabled = IsVisible;
        if (!IsVisible) _model.Leave();
    }

    void OnTilesLoaded(object sender, RoutedEventArgs e)
    {
        _tiles = (UniformGrid)sender;
        ArrangeTiles();
    }

    void ArrangeTiles()
    {
        if (_tiles is not null) _tiles.Columns = ActualWidth < NarrowBelow ? 2 : 4;
    }

    async void OnStop(object sender, RoutedEventArgs e) => await _model.StopAsync((RunningRow)((FrameworkElement)sender).DataContext);
    async void OnStopAll(object sender, RoutedEventArgs e) => await _model.StopAllAsync();
    void OnHint(object sender, RoutedEventArgs e) => ((Hint)((FrameworkElement)sender).DataContext).Open();
}
