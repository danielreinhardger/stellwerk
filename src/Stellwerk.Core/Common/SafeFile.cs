using System.Text;

namespace Stellwerk.Core.Common;

public static class SafeFile
{
    /// <summary>Replaces a file as a whole: after a crash there is either the old or the new content, never half of it.</summary>
    public static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var draft = path + ".tmp";
        using (var stream = new FileStream(draft, FileMode.Create))
        {
            stream.Write(Encoding.UTF8.GetBytes(text));
            stream.Flush(flushToDisk: true);
        }
        File.Move(draft, path, overwrite: true);
    }
}
