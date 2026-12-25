namespace Stellwerk.Tests.Support;

/// <summary>For tests that write files. Each test gets an empty folder, which goes away with it.</summary>
public abstract class TemporaryFolder : IDisposable
{
    protected string Folder { get; } = Directory.CreateTempSubdirectory("stellwerk-").FullName;

    public virtual void Dispose() => Directory.Delete(Folder, recursive: true);

    /// <summary>The path of a file or folder in it, which need not exist.</summary>
    protected string In(params string[] parts) => Path.Combine([Folder, .. parts]);

    protected string Write(string name, string text)
    {
        var file = In(name);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
        return file;
    }
}
