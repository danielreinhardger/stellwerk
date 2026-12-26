using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using Stellwerk.Common;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Common;

/// <summary>The part of the theme that shows the details of an entry, with real controls.</summary>
public class DetailsPlaceTests
{
    static readonly string[] Themes = ["Basics", "Text", "Cards", "Controls", "Navigation", "Details"];

    [Fact]
    public void Details_appear_when_they_are_opened_and_go_away_again() => WindowThread.Run(() =>
    {
        // The parts of the theme only find each other inside an application.
        var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        foreach (var theme in Themes)
            app.Resources.MergedDictionaries.Add(new() { Source = new($"pack://application:,,,/Stellwerk;component/Theme/{theme}.xaml") });

        var entry = new Entry { Details = new(() => [new Fact("Company", "Contoso")]) };
        var place = new ContentPresenter { Style = (Style)app.FindResource("DetailsPlace") };
        place.SetBinding(ContentPresenter.ContentProperty, new Binding());
        var card = new Border { Child = place, DataContext = entry };

        Assert.Equal(0, HeightOf(card));
        entry.Details.IsOpen = true;
        Assert.True(HeightOf(card) > 0);
        entry.Details.IsOpen = false;
        Assert.Equal(0, HeightOf(card));
        Assert.Equal(0, HeightOf(new Border { Child = new ContentPresenter { Style = place.Style, Content = new Entry() } }));
    });

    static double HeightOf(UIElement element)
    {
        element.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);       // bindings follow a little later
        element.Measure(new(500, 500));
        return element.DesiredSize.Height;
    }
}
