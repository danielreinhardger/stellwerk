using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Stellwerk.Common;
using Stellwerk.Lists;
using Stellwerk.Shell;

namespace Stellwerk.Dev;

/// <summary>Developer aid: saves every page as a picture and changes nothing. README.md says how to call it.</summary>
sealed class Screenshots(Window window, ShellModel shell, string folder)
{
    public const string Switch = "--screenshots";
    static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(10), ShortPause = TimeSpan.FromMilliseconds(500);

    public async Task TakeAsync()
    {
        Directory.CreateDirectory(folder);
        foreach (var page in shell.Navigation.Items)
        {
            await VisitAsync(page);
            Save(page.Title);
        }
        await TakeToolTipAsync();
        await TakeSelectionAsync();
        await TakeDialogAsync();
        await TakeNarrowWindowAsync();
    }

    async Task VisitAsync(NavItem page)
    {
        shell.Navigation.Selected = page;
        // Home looks twice before it knows what is in use, and pictures arrive a little later everywhere.
        await Task.Delay(page.Id == PageId.Home ? TimeSpan.FromSeconds(5) : 2 * ShortPause);
        for (var waited = TimeSpan.Zero; waited < LongestWait && page.Page.Model is ListModel { WaitingFor: not "" }; waited += ShortPause)
            await Task.Delay(ShortPause);
    }

    // The other pictures show states that only appear on use.

    async Task TakeToolTipAsync()
    {
        shell.Navigation.Go(PageId.Home);
        await Task.Delay(ShortPause);
        var (owner, tip) = Below(window).OfType<FrameworkElement>()
            .Select(e => (Owner: e, Tip: e.ToolTip as ToolTip)).FirstOrDefault(e => e.Tip is not null && e.Owner.IsVisible);
        if (tip is null) return;        // nothing runs in the background
        (tip.PlacementTarget, tip.IsOpen) = (owner, true);
        await Task.Delay(ShortPause);
        Save("x-tooltip", tip);
        tip.IsOpen = false;
    }

    static IEnumerable<DependencyObject> Below(DependencyObject element) =>
        Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(element)).Select(i => VisualTreeHelper.GetChild(element, i))
            .SelectMany(child => Below(child).Prepend(child));

    async Task TakeSelectionAsync()
    {
        var updates = shell.Navigation.Items.Single(i => i.Id == PageId.Updates);
        shell.Navigation.Selected = updates;
        var list = (ListModel)updates.Page.Model;
        list.SelectRecommended();
        await Task.Delay(ShortPause);
        Save("x-selection");
        list.ClearSelection();
    }

    async Task TakeDialogAsync()
    {
        var logo = Icons.ForPackage("Microsoft.WindowsStore_8wekyb3d8bbwe");
        _ = shell.Dialog.AskAsync(new("Uninstall 2 apps?",
            "Undo installs the app again, but settings and data stored inside it are gone for good.", "Uninstall",
            [
                new Entry { Title = "Microsoft Store", Detail = "12 MB", Picture = logo },
                new Entry { Title = "A program without a picture", Detail = "78 MB" },
            ]));
        await Task.Delay(ShortPause);
        Save("x-dialog");
        shell.Dialog.Answer(false);
    }

    async Task TakeNarrowWindowAsync()
    {
        shell.Navigation.Go(PageId.Home);
        (window.Width, window.Height) = (760, 900);
        shell.Messages.Show(new("Stopped 3", "24 MB free again. 1 still runs, see the note there.", Tone.Warn));
        await Task.Delay(3 * ShortPause);
        Save("x-narrow");
    }

    void Save(string name) => Save(name, (FrameworkElement)window.Content);

    void Save(string name, FrameworkElement content)
    {
        var area = new Rect(0, 0, content.ActualWidth, content.ActualHeight);
        var picture = new DrawingVisual();
        using (var drawing = picture.RenderOpen())
        {
            // The window itself is see-through, because Windows draws its background.
            drawing.DrawRectangle((Brush)window.FindResource("SolidBackgroundFillColorBaseBrush"), null, area);
            drawing.DrawRectangle(new VisualBrush(content)
            {
                ViewboxUnits = BrushMappingMode.Absolute,
                Viewbox = area,
                Stretch = Stretch.None,
                AlignmentX = AlignmentX.Left,
                AlignmentY = AlignmentY.Top,
            }, null, area);
        }
        var scale = VisualTreeHelper.GetDpi(content);
        var bitmap = new RenderTargetBitmap((int)(area.Width * scale.DpiScaleX), (int)(area.Height * scale.DpiScaleY),
            scale.PixelsPerInchX, scale.PixelsPerInchY, PixelFormats.Pbgra32);
        bitmap.Render(picture);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(Path.Combine(folder, name + ".png"));
        encoder.Save(file);
    }
}
