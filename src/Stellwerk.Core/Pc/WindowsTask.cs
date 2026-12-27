using System.Runtime.InteropServices;

namespace Stellwerk.Core.Pc;

/// <summary>A scheduled task that came with Windows. Stellwerk only turns it on or off.</summary>
/// <param name="path">With its folder, as in the task scheduler.</param>
public sealed class WindowsTask(string path)
{
    /// <summary>Null when this Windows does not have it.</summary>
    public bool? IsEnabled
    {
        get
        {
            try { return ScheduledTask.Root().GetTask(path).GetEnabled(); }
            catch (Exception e) when (e is IOException or COMException or UnauthorizedAccessException) { return null; }
        }
    }

    /// <summary>Also ends a run that is still going.</summary>
    internal void Switch(bool on)
    {
        try
        {
            var task = ScheduledTask.Root().GetTask(path);
            task.SetEnabled(on);
            if (!on) task.Stop(0);
        }
        catch (Exception e) when (ComClass.Explain(e) is { } explained) { throw explained; }
    }
}
