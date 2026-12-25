using System.Globalization;
using System.Security.Principal;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace Stellwerk.Core.Pc;

/// <summary>One registry value. Data is its kind and content such as "dword:1", or null when the value does not exist.</summary>
public sealed record RegistryItem(string Key, string Name, string? Data)
{
    public const string Machine = @"HKLM\", User = @"HKCU\";

    public bool IsSameAs(RegistryItem other) =>
        Key.Equals(other.Key, StringComparison.OrdinalIgnoreCase) && Name.Equals(other.Name, StringComparison.OrdinalIgnoreCase);

    [JsonIgnore] public bool IsPolicy => Key.Contains(@"\Policies\", StringComparison.OrdinalIgnoreCase);

    /// <summary>Windows protects policies of a user from that user.</summary>
    [JsonIgnore]
    public bool NeedsAdmin =>
        !Key.StartsWith(User, StringComparison.OrdinalIgnoreCase) || IsPolicy;
}

/// <summary>The registry as one user sees it.</summary>
/// <param name="userId">Whose settings HKCU means. The elevated helper runs under another account, so it has to know. Null = own.</param>
public sealed class RegistryValues(string? userId = null)
{
    /// <summary>The user who runs this program.</summary>
    public static string Me
    {
        get
        {
            using var identity = WindowsIdentity.GetCurrent();
            return identity.User!.Value;
        }
    }

    /// <summary>The same values as they are now.</summary>
    public List<RegistryItem> Now(IEnumerable<RegistryItem> items) => [.. items.Select(i => i with { Data = Read(i) })];

    public string? Read(RegistryItem item)
    {
        var (root, path) = Locate(item.Key);
        using var key = root.OpenSubKey(path);
        if (key?.GetValue(item.Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) is not { } data) return null;
        return key.GetValueKind(item.Name) switch
        {
            RegistryValueKind.DWord => $"dword:{(uint)(int)data}",
            RegistryValueKind.QWord => $"qword:{(ulong)(long)data}",
            RegistryValueKind.String => "text:" + data,
            RegistryValueKind.ExpandString => "expand:" + data,
            RegistryValueKind.MultiString => "list:" + JsonSerializer.Serialize((string[])data),
            RegistryValueKind.Binary => "binary:" + Convert.ToHexString((byte[])data),
            var other => throw new InvalidOperationException($"{item.Name} has a kind that cannot be saved ({other})."),
        };
    }

    public void Write(RegistryItem item)
    {
        var (root, path) = Locate(item.Key);
        if (item.Data is null)
        {
            using var old = root.OpenSubKey(path, writable: true);
            old?.DeleteValue(item.Name, throwOnMissingValue: false);
            return;
        }
        var (data, kind) = Parse(item.Data);
        using var key = root.CreateSubKey(path);
        key.SetValue(item.Name, data, kind);
    }

    static (object Data, RegistryValueKind Kind) Parse(string text)
    {
        if (text.Split(':', 2) is not [var kind, var content]) throw new FormatException($"Unknown value {text}");
        return kind switch
        {
            "dword" => ((int)uint.Parse(content, CultureInfo.InvariantCulture), RegistryValueKind.DWord),
            "qword" => ((long)ulong.Parse(content, CultureInfo.InvariantCulture), RegistryValueKind.QWord),
            "text" => (content, RegistryValueKind.String),
            "expand" => (content, RegistryValueKind.ExpandString),
            "list" => (JsonSerializer.Deserialize<string[]>(content)!, RegistryValueKind.MultiString),
            "binary" => (Convert.FromHexString(content), RegistryValueKind.Binary),
            _ => throw new FormatException($"Unknown value {text}"),
        };
    }

    /// <summary>Keys that do not exist yet and would be created, parents included.</summary>
    public List<string> MissingKeys(IEnumerable<RegistryItem> items)
    {
        var missing = new List<string>();
        foreach (var key in items.Select(i => i.Key).Distinct(StringComparer.OrdinalIgnoreCase))
            foreach (var part in WithParents(key).TakeWhile(part => !Exists(part)))
                if (!missing.Contains(part, StringComparer.OrdinalIgnoreCase)) missing.Add(part);
        return missing;
    }

    /// <summary>The key, its parent and so on, down to the first level below the root.</summary>
    static IEnumerable<string> WithParents(string key)
    {
        for (var part = key; part.Count(c => c == '\\') > 1; part = part[..part.LastIndexOf('\\')]) yield return part;
    }

    bool Exists(string key)
    {
        var (root, path) = Locate(key);
        using var found = root.OpenSubKey(path);
        return found is not null;
    }

    public void RemoveIfEmpty(string key)
    {
        var (root, path) = Locate(key);
        using (var found = root.OpenSubKey(path))
            if (found is null || found.ValueCount + found.SubKeyCount > 0) return;
        root.DeleteSubKey(path, throwOnMissingSubKey: false);
    }

    (RegistryKey Root, string Path) Locate(string key)
    {
        if (key.StartsWith(RegistryItem.Machine, StringComparison.OrdinalIgnoreCase))
            return (Registry.LocalMachine, key[RegistryItem.Machine.Length..]);
        if (!key.StartsWith(RegistryItem.User, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException($"Unknown registry root in {key}");
        var path = key[RegistryItem.User.Length..];
        return userId is null || userId == Me ? (Registry.CurrentUser, path) : (Registry.Users, $@"{userId}\{path}");
    }
}
