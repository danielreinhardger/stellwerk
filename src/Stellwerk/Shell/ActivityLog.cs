using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using Stellwerk.Common;

namespace Stellwerk.Shell;

/// <summary>One line of the log. An object of its own, because the window has to tell lines with the same text apart.</summary>
public sealed partial class LogLine(string text)
{
    public string Text => text;
    public override string ToString() => text;

    /// <summary>
    /// What a message shows of a line. noid-privacy begins its lines with a time, a level and a part. Null for lines without a word.
    /// </summary>
    public static string? InShort(string line)
    {
        var text = Prefix().Replace(line, "").Trim();
        return text.Any(char.IsLetter) ? text : null;
    }

    [GeneratedRegex(@"^\s*\[\d{4}-\d\d-\d\d [\d:]+\] (\[\w+\] ?)+")] private static partial Regex Prefix();
}

/// <summary>Everything that was done since the start, line by line. May be written from any thread.</summary>
public sealed class ActivityLog(IUiThread ui)
{
    const int MostLines = 3000;

    public ObservableCollection<LogLine> Lines { get; } = [];
    public event Action<string>? Written;

    public void Write(string line) => ui.Post(() =>
    {
        Lines.Add(new(line));
        if (Lines.Count > MostLines) Lines.RemoveAt(0);
        Written?.Invoke(line);
    });
}
