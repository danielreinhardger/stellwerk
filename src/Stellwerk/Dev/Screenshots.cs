using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Stellwerk.Common;
using Stellwerk.Home;
using Stellwerk.Lists;
using Stellwerk.Privacy;
using Stellwerk.Shell;
using Windows.Graphics.Imaging;
using WinRT.Interop;

namespace Stellwerk.Dev;

/// <summary>Developer aid: saves every page as a picture and changes nothing. README.md says how to call it.</summary>
sealed class Screenshots(MainWindow window, ShellModel shell, string folder)
{
    public const string Switch = "--screenshots";
    static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(10), ShortPause = TimeSpan.FromMilliseconds(500);

    /// <summary>Takes all pictures and ends the program.</summary>
    /// <param name="look">Light, Dark or HighContrast, then width and height. All of it can be left out.</param>
    public async Task TakeAsync(string[] look)
    {
        if (look is [var theme, ..]) window.Use(theme == ContrastColours.Look ? ElementTheme.Light : Enum.Parse<ElementTheme>(theme));
        if (look is [_, var width, var height]) window.PlaceOnScreen(int.Parse(width), int.Parse(height));
        Directory.CreateDirectory(folder);
        foreach (var page in shell.Navigation.Items)
        {
            await VisitAsync(page);
            await SaveAsync(page.Title);
        }
        await TakeDetailsAsync();
        await TakeProtectionAsync();
        await TakeToolTipAsync();
        await TakeSelectionAsync();
        await TakeDialogAsync();
        await TakeProgressAsync();
        await TakeMessagesAsync();
        await TakeNarrowWindowAsync();
        Application.Current.Exit();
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

    async Task TakeDetailsAsync()
    {
        shell.Navigation.Go(PageId.Home);
        await Task.Delay(ShortPause);
        var running = ((HomeModel)shell.Navigation.Selected!.Page.Model).Running;
        if (running.Idle.FirstOrDefault()?.Details is not { } details) return;      // nothing runs in the background
        details.IsOpen = true;
        await Task.Delay(3 * ShortPause);
        await SaveAsync("x-details");
        details.IsOpen = false;
        await Task.Delay(ShortPause);
    }

    /// <summary>What the last check has found about every part.</summary>
    async Task TakeProtectionAsync()
    {
        shell.Navigation.Go(PageId.Privacy);
        await Task.Delay(2 * ShortPause);
        var parts = ((PrivacyModel)shell.Navigation.Selected!.Page.Model).Modules;
        foreach (var part in parts) part.Details!.IsOpen = true;
        await Task.Delay(ShortPause);
        await SaveAsync("x-protection");
        foreach (var part in parts) part.Details!.IsOpen = false;
        shell.Navigation.Go(PageId.Home);
        await Task.Delay(2 * ShortPause);
    }

    async Task TakeToolTipAsync()
    {
        if (Below(window.Content).OfType<Card>().FirstOrDefault(card => card.Tip is not null) is not { } card) return;
        var tip = new ToolTip { Content = card.Tip };
        ToolTipService.SetToolTip(card, tip);
        tip.IsOpen = true;
        await Task.Delay(ShortPause);
        if (WindowPicture.OpenPopup() is { } popup) await SaveAsync("x-tooltip", WindowPicture.Take(popup));
        tip.IsOpen = false;
    }

    static IEnumerable<DependencyObject> Below(DependencyObject element) =>
        Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(element)).Select(i => VisualTreeHelper.GetChild(element, i))
            .SelectMany(child => Below(child).Prepend(child));

    async Task TakeSelectionAsync()
    {
        shell.Navigation.Go(PageId.Updates);
        var list = (ListModel)shell.Navigation.Selected!.Page.Model;
        list.SelectRecommended();
        await Task.Delay(2 * ShortPause);
        await SaveAsync("x-selection");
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
        await Task.Delay(2 * ShortPause);
        await SaveAsync("x-dialog");
        shell.Dialog.Answer(false);
        await Task.Delay(ShortPause);
    }

    async Task TakeProgressAsync()
    {
        shell.Messages.Begin("Update 5 programs");
        shell.Messages.FollowSteps("2 of 5: Contoso Editor, downloading…", "Stop after this one", () => { });
        shell.Messages.Progress = 0.3;
        await Task.Delay(2 * ShortPause);
        await SaveAsync("x-progress");
        shell.Messages.End();
    }

    async Task TakeMessagesAsync()
    {
        shell.Navigation.Go(PageId.Home);
        var logo = await Icons.ForPackage("Microsoft.WindowsStore_8wekyb3d8bbwe");
        shell.Messages.ShowsDetails = true;
        await SaveMessageAsync("x-results", new("Stopped 4", "388 MB free again. 1 still runs, see the note there.", Tone.Warn,
            Results: OutcomeList.Arrange(
            [
                new("Scanner service", Glyphs.Services, null, Problem: "Something uses it right now."),
                new("Compiler server", Glyphs.Program, null, "243 MB", 243),
                new("Build worker", Glyphs.Program, null, "140 MB", 140),
                new("Microsoft Store Install Service", Glyphs.Program, logo, "5,0 MB", 5),
                new("Phone Service", Glyphs.Services, null, "stopped"),
            ])));
        await SaveMessageAsync("x-changed", new("Changed 4 services, but 1 of 4 did not work", "Access is denied.", Tone.Warn, "Undo",
            Results: OutcomeList.Arrange(
            [
                new("IP Helper", Glyphs.Services, null, "disabled"),
                new("Shell Hardware Detection", Glyphs.Services, null, "manual",
                    Note: "Start type is set, but it is still running. It takes effect at the next restart."),
                new("Contoso Agent", Glyphs.Services, null, Problem: "Access is denied."),
                new("Wi-Fi", Glyphs.Wifi, null, "off"),
            ])));
        shell.Log.Write("[12:00:00] Change 4 services");
        shell.Log.Write("  Contoso Agent: Access is denied");
        shell.Messages.PrefersLog = true;
        await Task.Delay(2 * ShortPause);
        await SaveAsync("x-log");
        shell.Messages.ShowsDetails = false;
        shell.Messages.Show(new("Stopped Contoso Editor", "30 MB free again.", ActionText: "Start again"));
        await Task.Delay(2 * ShortPause);
        await SaveAsync("x-message");
        shell.Messages.IsOpen = false;
    }

    async Task SaveMessageAsync(string name, Message message)
    {
        shell.Messages.Show(message);
        await Task.Delay(3 * ShortPause);
        await SaveAsync(name);
    }

    async Task TakeNarrowWindowAsync()
    {
        shell.Navigation.Go(PageId.Home);
        window.PlaceOnScreen(760, 900);
        shell.Messages.Show(new("Stopped 3", "24 MB free again. 1 still runs, see the note there.", Tone.Warn));
        await Task.Delay(3 * ShortPause);
        await SaveAsync("x-narrow");
    }

    Task SaveAsync(string name) => SaveAsync(name, WindowPicture.Take(WindowNative.GetWindowHandle(window)));

    async Task SaveAsync(string name, Picture picture)
    {
        await using var file = File.Create(Path.Combine(folder, name + ".png"));
        using var stream = file.AsRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
        const double ordinary = 96;
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, (uint)picture.Width, (uint)picture.Height,
            ordinary, ordinary, picture.Pixels);
        await encoder.FlushAsync();
    }
}
