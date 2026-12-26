using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Stellwerk.Common;
using Stellwerk.Shell;

namespace Stellwerk.Home;

public sealed partial class HomePage : UserControl, IScrollable
{
    static readonly TimeSpan BetweenLooks = TimeSpan.FromSeconds(3);

    readonly HomeModel _model;
    readonly DispatcherTimer _timer = new() { Interval = BetweenLooks };

    public HomePage(HomeModel model)
    {
        _model = model;
        InitializeComponent();
        _timer.Tick += OnTick;
        Loaded += (_, _) => _timer.Start();
        Unloaded += (_, _) =>
        {
            _timer.Stop();
            model.Leave();
        };
    }

    ScrollViewer IScrollable.Scroller => Scroller;

    /// <summary>Not while the window is minimised.</summary>
    async void OnTick(object? sender, object e)
    {
        if (XamlRoot is { IsHostVisible: true }) await _model.RefreshAsync();
    }

    /// <summary>Four in a row or two by two, but never three and one.</summary>
    void OnTilesResized(object sender, SizeChangedEventArgs e) =>
        TileGrid.MaximumRowsOrColumns = e.NewSize.Width < 4 * TileGrid.MinItemWidth + 3 * TileGrid.MinColumnSpacing ? 2 : 4;

    internal static GridLength Part(double share) => new(share, GridUnitType.Star);
    internal static GridLength Rest(double share) => new(1 - share, GridUnitType.Star);
    internal static string NameOfStop(string title) => $"Stop {title}";
    internal static bool IsLooking(string glyph) => glyph == "";

    async void OnStop(object sender, RoutedEventArgs e) => await _model.StopAsync(sender.Entry<RunningRow>());
    async void OnStopAll(object sender, RoutedEventArgs e) => await _model.StopAllAsync();
    void OnHint(object sender, RoutedEventArgs e) => sender.Entry<Hint>().Open();
}
