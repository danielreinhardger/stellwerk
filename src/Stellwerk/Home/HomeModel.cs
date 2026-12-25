using System.ComponentModel;
using Stellwerk.Shell;

namespace Stellwerk.Home;

/// <summary>Looks at the PC again and again, and hands what it finds to the parts of the page.</summary>
public sealed class HomeModel(IPcWatch pc, RunningList running, AfterStartSwitch afterStart, AutoStopSwitch autoStop, HintList hints,
    INavigator navigator) : IPage
{
    bool _isLooking;
    bool _canSleepDeeply = true;

    public Dashboard Dashboard { get; } = new();
    public RunningList Running => running;
    public AfterStartSwitch AfterStart => afterStart;
    public AutoStopSwitch AutoStop => autoStop;
    public HintList Hints => hints;

    public async Task LoadAsync()
    {
        pc.LookDeeplyNext();
        await RefreshAsync();
        await Task.WhenAll(afterStart.RefreshAsync(), autoStop.RefreshAsync());
        await hints.LookAsync(_canSleepDeeply);
    }

    /// <summary>One more look, unless the last one is still going on.</summary>
    public async Task RefreshAsync()
    {
        if (_isLooking) return;
        _isLooking = true;
        try { Show(await pc.LookAsync()); }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception) { running.ShowProblem(e.Message); }
        finally { _isLooking = false; }
    }

    public async Task StopAsync(RunningRow row)
    {
        await running.StopAsync(row);
        AfterStopping();
    }

    public async Task StopAllAsync()
    {
        await running.StopAllAsync();
        AfterStopping();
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

    void AfterStopping()
    {
        ShowBadge();
        pc.LookDeeplyNext();
    }

    void ShowBadge() => navigator.SetBadge(PageId.Home, running.IdleCount > 0 ? running.IdleCount.ToString() : "");
}
