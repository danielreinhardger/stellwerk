using Stellwerk.Core.Changes;
using Stellwerk.Core.Pc;

namespace Stellwerk.Core.Services;

/// <summary>Notes which services ran before a change, so that undo can start them again. The target is the name of the service.</summary>
static class WhatRan
{
    const string WasRunning = "running", StoppedWithIt = "dependents";

    /// <param name="withDependents">Windows stops them as well when the service is stopped.</param>
    public static void Note(ChangeItem item, bool withDependents)
    {
        item.Data[WasRunning] = WindowsServices.IsRunning(item.Target).ToString();
        if (!withDependents) return;
        var others = WindowsServices.Dependents(item.Target).FindAll(WindowsServices.IsRunning);
        if (others.Count > 0) item.Data[StoppedWithIt] = string.Join(',', others);
    }

    public static void StartAgain(ChangeItem item)
    {
        if (item.Data.GetValueOrDefault(WasRunning) != bool.TrueString) return;
        WindowsServices.Start(item.Target);
        var stopped = item.Data.GetValueOrDefault(StoppedWithIt)?.Split(',') ?? [];
        foreach (var service in WindowsServices.Dependents(item.Target).Intersect(stopped)) WindowsServices.Start(service);
    }
}
