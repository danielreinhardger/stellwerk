using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace Stellwerk.Core.Pc;

public enum LinkKind { Cable, Wifi, Other }

/// <summary>A network connection that is up.</summary>
/// <param name="LeadsOut">It has a gateway, so it reaches more than the devices next to it.</param>
public sealed record NetworkLink(LinkKind Kind, bool LeadsOut)
{
    public static List<NetworkLink> Read() => [.. NetworkInterface.GetAllNetworkInterfaces()
        .Where(adapter => adapter.OperationalStatus == OperationalStatus.Up)
        .Select(adapter => new NetworkLink(KindOf(adapter), adapter.GetIPProperties().GatewayAddresses.Count > 0))];

    /// <summary>
    /// Whether this PC stays in its network without Wi-Fi. A cable without a way out may only go to a NAS while Wi-Fi leads to the
    /// internet. When no Wi-Fi is connected, a virtual switch has taken over the address of the cable.
    /// </summary>
    public static bool IsCableEnough(IReadOnlyCollection<NetworkLink> links)
    {
        var usesWifi = links.Any(link => link.Kind == LinkKind.Wifi);
        return links.Any(link => link.Kind == LinkKind.Cable && (link.LeadsOut || !usesWifi));
    }

    /// <summary>Bluetooth, phones, VPNs and virtual switches all call themselves Ethernet, so Windows is asked what is behind it.</summary>
    internal static LinkKind KindOf(NetworkInterface adapter)
    {
        if (adapter.NetworkInterfaceType == NetworkInterfaceType.Wireless80211) return LinkKind.Wifi;
        if (!Guid.TryParse(adapter.Id, out var id)) return LinkKind.Other;
        var entry = new Entry();
        if (ConvertInterfaceGuidToLuid(id, out entry.Luid) != 0 || GetIfEntry2(ref entry) != 0) return LinkKind.Other;
        return (entry.Flags & Entry.Hardware) != 0 && entry.Medium == Entry.Ethernet ? LinkKind.Cable : LinkKind.Other;
    }

    /// <summary>MIB_IF_ROW2, as far as it matters here.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 1352)]
    struct Entry
    {
        public const int Hardware = 1, Ethernet = 14;       // a flag, and NdisPhysicalMedium802_3
        [FieldOffset(0)] public ulong Luid;
        [FieldOffset(1140)] public int Medium;
        [FieldOffset(1152)] public byte Flags;
    }

    [DllImport("iphlpapi.dll")] static extern uint ConvertInterfaceGuidToLuid(in Guid id, out ulong luid);
    [DllImport("iphlpapi.dll")] static extern uint GetIfEntry2(ref Entry entry);
}
