using System.ComponentModel;
using Stellwerk.Shell;

namespace Stellwerk.Home;

/// <summary>Looks at the PC again and again, and hands what it finds to the parts of the page.</summary>
public sealed class HomeModel(IPcWatch pc, RunningList running, PrintSwitch printing, AfterStartSwitch afterStart, AutoStopSwitch autoStop,
    HintList hints, INavigator navigator) : IPage
{
    bool _isLooking, _isOutdated;
    bool _canSleepDeeply = true;

    public Dashboard Dashboard { get; } = new();
    public RunningList Running => running;
    public PrintSwitch Printing => printing;
    public AfterStartSwitch AfterStart => afterStart;
    public AutoStopSwitch AutoStop => autoStop;
    public HintList Hints => hints;

    public async Task LoadAsync()
    {
        pc.LookDeeplyNext();
        await RefreshAsync();
        await Task.WhenAll(printing.RefreshAsync(), afterStart.RefreshAsync(), autoStop.RefreshAsync());
        await hints.LookAsync(_canSleepDeeply);
    }

    /// <summary>One more look, unless the last one is still going on.</summary>
    public async Task RefreshAsync()
    {
        if (_isLooking) return;
        _isLooking = true;
        try
        {
            do
            {
                _isOutdated = false;
                Show(await pc.LookAsync());
            }
            while (_isOutdated);
        }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception) { running.ShowProblem(e.Message); }
        finally { _isLooking = false; }
    }

    public async Task StopAsync(RunningRow row)
    {
        await running.StopAsync(row);
        await LookAfterStoppingAsync();
    }

    public async Task StopAllAsync()
    {
        await running.StopAllAsync();
        await LookAfterStoppingAsync();
    }

    /// <summary>The page is no longer visible.</summary>
    public void Leave() => pc.SaveNotes();

    void Show(PcLook look)
    {
        _canSleepDeeply = look.CanSleepDeeply;
        Dashboard.Show(look);
        running.Show(look.Scan.Items);
        afterStart.Offer(look.Scan.Items);
        ShowBadge();
    }

    /// <summary>Right away, because the tiles still say what was there before. A look that is going on began too early for that.</summary>
    async Task LookAfterStoppingAsync()
    {
        ShowBadge();
        pc.LookDeeplyNext();
        _isOutdated = true;
        await RefreshAsync();
    }

    void ShowBadge() => navigator.SetBadge(PageId.Home, running.IdleCount > 0 ? running.IdleCount.ToString() : "");
}
