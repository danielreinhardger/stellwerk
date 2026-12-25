using System.Text;

namespace Stellwerk.Core.Changes;

/// <summary>The helper has no window, so it writes what it does to a file.</summary>
sealed class LogFile(string path) : IRunObserver, IDisposable
{
    readonly StreamWriter _writer =
        new(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite)) { AutoFlush = true };
    readonly Lock _lock = new();

    public void Log(string line)
    {
        lock (_lock) _writer.WriteLine(line);
    }

    public void OnStep(ChangeItem item, string step) { }

    public void Dispose() => _writer.Dispose();
}

/// <summary>Reads what was added to a log since the last look.</summary>
sealed class LogTail(string path)
{
    long _position;

    public void Pump(Action<string> log)
    {
        if (!File.Exists(path)) return;
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        file.Position = _position;
        using var reader = new StreamReader(file);
        var text = reader.ReadToEnd();
        var end = text.LastIndexOf('\n');       // a line that is still being written comes with the next look
        if (end < 0) return;
        _position += Encoding.UTF8.GetByteCount(text[..(end + 1)]);
        foreach (var line in text[..end].Split('\n')) log(line.TrimEnd('\r'));
    }
}
