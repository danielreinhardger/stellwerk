namespace Stellwerk.Core.Updates;

/// <summary>Asking Windows Update is slow, so everyone who wants to know shares one answer for a while.</summary>
public sealed class SharedWindowsUpdate(Func<WindowsUpdateState>? read = null)
{
    static readonly TimeSpan Fresh = TimeSpan.FromMinutes(15);

    readonly Func<WindowsUpdateState> _read = read ?? WindowsUpdate.Read;
    Task<WindowsUpdateAnswer>? _answer;
    DateTime _asked;

    /// <param name="again">Ask again even if the last answer is recent.</param>
    public Task<WindowsUpdateAnswer> AskAsync(bool again = false)
    {
        var isOld = _answer is { IsCompleted: true } && (again || DateTime.UtcNow - _asked > Fresh);
        if (_answer is not null && !isOld) return _answer;
        _asked = DateTime.UtcNow;
        return _answer = Task.Run(Ask);
    }

    WindowsUpdateAnswer Ask()
    {
        try { return new(_read(), null); }
        catch (Exception e) { return new(null, e.Message); }
    }
}

/// <summary>Either the state or the reason why there is none.</summary>
public sealed record WindowsUpdateAnswer(WindowsUpdateState? State, string? Problem);
