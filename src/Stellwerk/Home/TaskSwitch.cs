using Stellwerk.Common;
using Stellwerk.Core.Changes;
using Stellwerk.Shell;

namespace Stellwerk.Home;

/// <summary>A switch for something that runs by itself. Whatever is tried, it ends up in the state the PC reports.</summary>
public abstract partial class TaskSwitch(Worker worker) : Observable
{
    bool _isOn;
    string _text = "";

    /// <summary>Setting it changes the PC.</summary>
    public bool IsOn
    {
        get => _isOn;
        set
        {
            if (Set(ref _isOn, value)) _ = ChangeAsync(value);
        }
    }

    /// <summary>What it does, and what it did last.</summary>
    public string Text { get => _text; private set => Set(ref _text, value); }

    public async Task RefreshAsync()
    {
        var (isOn, text) = await Task.Run(Read);
        Set(ref _isOn, isOn, nameof(IsOn));
        Text = text;
    }

    async Task ChangeAsync(bool on)
    {
        await worker.ApplyAsync(PlanFor(on));
        await RefreshAsync();
    }

    /// <summary>Asks the PC. Runs in the background.</summary>
    protected abstract (bool IsOn, string Text) Read();
    protected abstract ChangeSet PlanFor(bool on);
}
