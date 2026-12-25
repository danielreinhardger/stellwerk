namespace Stellwerk.Common;

/// <summary>Numbers and times as words.</summary>
public static class Format
{
    const long Megabyte = 1 << 20, Gigabyte = 1 << 30;

    public static string Bytes(long bytes) =>
        bytes >= Gigabyte ? $"{(double)bytes / Gigabyte:0.0} GB"
        : bytes >= 10 * Megabyte ? $"{(double)bytes / Megabyte:0} MB"
        : $"{(double)bytes / Megabyte:0.0} MB";

    /// <summary>"4.170", written the way this PC writes numbers.</summary>
    public static string Number(long number) => number.ToString("N0");

    /// <summary>"1 service", "3 services".</summary>
    public static string Count(int number, string one, string? many = null) => number == 1 ? $"1 {one}" : $"{number} {many ?? one + "s"}";

    /// <summary>"today, 10:14"</summary>
    public static string When(DateTime time) =>
        time.Date == DateTime.Today ? $"today, {time:t}"
        : time.Date == DateTime.Today.AddDays(-1) ? $"yesterday, {time:t}"
        : $"{time:d}, {time:t}";

    public static string Duration(TimeSpan time) =>
        time.TotalMinutes < 1 ? "less than a minute"
        : time.TotalHours < 1 ? Count((int)time.TotalMinutes, "minute")
        : time.TotalDays < 1 ? Count((int)time.TotalHours, "hour")
        : Count((int)time.TotalDays, "day");

    /// <summary>"today, 10:14, for 3 hours"</summary>
    public static string Since(DateTime time) => $"{When(time)}, for {Duration(DateTime.Now - time)}";
}
