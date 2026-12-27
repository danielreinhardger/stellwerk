using Stellwerk.Common;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Running;
using Stellwerk.Core.Services;

namespace Stellwerk.Details;

/// <summary>What is known about a service.</summary>
public sealed class ServiceDetails(Journal journal, UsageLog usage)
{
    /// <param name="running">What Home knows about it, if it is asked from there.</param>
    public IReadOnlyList<Fact> Of(string service, RunningItem? running = null)
    {
        var rule = ServiceCatalog.Default.RuleFor(service);
        var now = ServiceTable.Read().Find(s => s.Is(service));
        var canBeJudged = rule?.Idle is not null;
        return new FactSheet
        {
            { "What it does", WhatItDoes(service, now) },
            { "Used right now", canBeJudged ? Describe.UsedNow(running) : null },
            { "Used before", canBeJudged ? Describe.UsedBefore(usage, RunningItem.IdOfService(service), running) : null },
            { "Running", Running(now) },
            { "Activity", running is null or { SharedWith: > 0 } ? null : Describe.Activity(running) },
            { "Starts", Starts(WindowsServices.StartTypeOf(service)) },
            { "Counts as used", rule?.Idle is { } idle ? CountsAsUsed(idle) : null },
            { "Without it, you lose", rule?.Lose },
            { "Last change here", Describe.LastChange(journal, ServiceOperation.Id, service) },
            { "Service name", service },
            { "File", WindowsServices.FileOf(service) is { } file ? Describe.File(file) : null },
        };
    }

    public IReadOnlyList<Fact> OfWifi(WifiState wifi, bool hasCable)
    {
        const string service = WifiState.Service;
        var now = ServiceTable.Read().Find(s => s.Is(service));
        var canUndo = wifi != WifiState.Off || journal.Read().InForce(WifiOperation.Id).Count > 0;
        return new FactSheet
        {
            { "What it does", WhatItDoes(service, now) },
            { "Network cable", hasCable ? "Connected" : "Not connected, or it does not lead to the internet" },
            { "Running", Running(now) },
            { "Starts", Starts(wifi.Start) },
            { "Sync task", wifi.Syncs ? "Runs after you sign in, even when the service is disabled" : "Off" },
            { "Without it, you lose", WifiState.Lose + " A laptop is offline as soon as you unplug the cable. Bluetooth keeps working." },
            { "To get it back", canUndo ? "Undo it under History. That works without a network, too." : null },
            { "Last change here", Describe.LastChange(journal, WifiOperation.Id, service) },
            { "Service name", service },
        };
    }

    /// <param name="turnedOffHere">Whether there is an undo record for it.</param>
    public IReadOnlyList<Fact> OfTuning(bool isOn, bool turnedOffHere) => new FactSheet
    {
        { "What it does", "Intel's driver for power and speed. On laptops and some ready-made PCs, it also takes part in cooling." },
        { "Running", isOn ? "Yes, as one of the processes called WUDFHost.exe" : "No" },
        { "Without it, you lose", IntelTuning.Lose + " Intel only offers that for some processors and games." },
        { "To get it back", isOn || turnedOffHere ? "Undo it under History." : "Select it here to turn it on." },
        { "What stays", "Intel's Innovation Platform Framework, which is another WUDFHost.exe. Its driver does not allow turning it off." },
        { "Last change here", Describe.LastChange(journal, IntelTuningOperation.Id, IntelTuning.HardwareId) },
        { "In Device Manager", "Under Software components, as Intel(R) Dynamic Tuning Technology" },
    };

    /// <summary>Some vendors only repeat the name, which is no answer.</summary>
    static string? WhatItDoes(string service, RunningService? now)
    {
        var description = WindowsServices.Description(service);
        return description == now?.Display ? null : description;
    }

    static string Running(RunningService? now)
    {
        if (now is null || ProcessTable.Read().Find(now.Pid) is not { } process) return "No";
        var others = ServiceTable.Read().Count(s => s.Pid == now.Pid) - 1;
        var shared = others > 0 ? $", shared with {Format.Count(others, "other service")}" : "";
        return $"Since {Format.Since(process.Created)}. Process {process.Pid}{shared}.";
    }

    internal static string Starts(string? startType) => startType switch
    {
        null => "Unknown",
        StartType.Manual => "Only when something asks for it (Manual)",
        StartType.Disabled => "Never (Disabled)",
        _ => $"With Windows ({startType})",
    };

    internal static string CountsAsUsed(IdleRule rule)
    {
        var signs = new List<string>();
        if (rule.Processes is { } programs) signs.Add($"while {AnyOf(programs)} runs");
        if (rule.Modules is { } modules) signs.Add($"while any program has loaded {AnyOf(modules)}");
        if (rule.Vpn) signs.Add("while a VPN is connected");
        if (rule.VirtualMachine) signs.Add("while a virtual machine runs");
        if (rule.Sharing) signs.Add("while this PC shares its internet connection");
        var text = string.Join(", or ", signs);
        return text == "" ? "Only while it works. Nothing else shows whether someone uses it." : char.ToUpper(text[0]) + text[1..];
    }

    static string AnyOf(string[] names) => names.Length == 1 ? names[0] : $"{string.Join(", ", names[..^1])} or {names[^1]}";
}
