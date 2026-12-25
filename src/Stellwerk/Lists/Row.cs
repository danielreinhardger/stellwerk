using Stellwerk.Common;
using Stellwerk.Core.Changes;
using Stellwerk.Shell;

namespace Stellwerk.Lists;

/// <summary>One entry of a list page.</summary>
public sealed class Row : Entry, IBatchRow
{
    bool _isSelected;
    string _meta = "", _state = "", _problem = "";
    Tone _tone;
    Phase _phase;
    long _size;

    public required RowGroup Group { get; init; }

    /// <summary>Makes the change that the page offers for this entry. Null when there is nothing to change.</summary>
    public Func<ChangeItem>? Change { get; init; }
    public bool CanSelect => Change is not null;
    public bool IsSelected { get => _isSelected; set => Set(ref _isSelected, value); }
    public bool IsRecommended { get; init; }

    /// <summary>Plain text on the right, such as the size.</summary>
    public string Meta { get => _meta; set => Set(ref _meta, value); }
    /// <summary>The small label on the right.</summary>
    public string State { get => _state; set => Set(ref _state, value); }
    public Tone Tone { get => _tone; set => Set(ref _tone, value); }
    /// <summary>Set while Stellwerk works on it.</summary>
    public Phase Phase { get => _phase; private set => Set(ref _phase, value); }
    /// <summary>Why the last attempt failed.</summary>
    public string Problem { get => _problem; set => Set(ref _problem, value); }

    public DateTime? Date { get; init; }
    /// <summary>In bytes. 0 = not known, or not yet.</summary>
    public long Size
    {
        get => _size;
        set
        {
            if (Set(ref _size, value) && value > 0) Meta = Format.Bytes(value);
        }
    }

    /// <summary>The same on every PC: in Turkish, "printer" and "PRINTER" would be different words.</summary>
    public bool Matches(string text)
    {
        return IsIn(Title) || IsIn(Detail);

        bool IsIn(string line) => line.Contains(text, StringComparison.InvariantCultureIgnoreCase);
    }

    public void Show(Phase phase, string state)
    {
        (Phase, State) = (phase, state);
        Tone = phase switch
        {
            Phase.Done => Tone.Good,
            Phase.Failed => Tone.Bad,
            _ => Tone.None,
        };
        if (phase == Phase.Waiting) Problem = "";
    }
}
