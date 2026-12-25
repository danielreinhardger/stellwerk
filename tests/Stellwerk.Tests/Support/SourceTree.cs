using System.Runtime.CompilerServices;

namespace Stellwerk.Tests.Support;

/// <summary>The source code these tests were built from.</summary>
static class SourceTree
{
    static readonly string[] MadeByTheBuild = ["bin", "obj", "dist"];

    /// <summary>The folder with src, tests and docs.</summary>
    public static string Root { get; } = Find();

    static string Find([CallerFilePath] string thisFile = "")
    {
        var folder = Path.GetDirectoryName(thisFile);
        while (folder is not null && !File.Exists(Path.Combine(folder, "docs", "architecture.md"))) folder = Path.GetDirectoryName(folder);
        return folder ?? throw new DirectoryNotFoundException($"No source folder above {thisFile}.");
    }

    public static string Read(string path) => File.ReadAllText(Path.Combine(Root, path));

    /// <summary>Every line of the matching files below a folder.</summary>
    public static IEnumerable<SourceLine> Lines(string folder, params string[] extensions) =>
        from file in Directory.EnumerateFiles(Path.Combine(Root, folder), "*", SearchOption.AllDirectories)
        let path = Path.GetRelativePath(Root, file).Replace('\\', '/')
        where extensions.Contains(Path.GetExtension(file)) && !path.Split('/').Intersect(MadeByTheBuild).Any()
        from line in File.ReadLines(file).Select((text, index) => new SourceLine(path, index + 1, text))
        select line;
}

/// <param name="Path">Below the source folder, with "/".</param>
sealed record SourceLine(string Path, int Number, string Text)
{
    public override string ToString() => $"{Path}:{Number}: {Text.Trim()}";
}
