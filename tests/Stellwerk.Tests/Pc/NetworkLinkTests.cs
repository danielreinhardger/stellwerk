using System.Net.NetworkInformation;
using Stellwerk.Core.Pc;

namespace Stellwerk.Tests.Pc;

public class NetworkLinkTests
{
    static readonly NetworkLink Cable = new(LinkKind.Cable, LeadsOut: true), LocalCable = new(LinkKind.Cable, LeadsOut: false);
    static readonly NetworkLink Wifi = new(LinkKind.Wifi, LeadsOut: true), Other = new(LinkKind.Other, LeadsOut: true);

    [Fact]
    public void A_cable_is_enough_when_it_does_not_need_Wifi_for_the_way_out()
    {
        Assert.True(NetworkLink.IsCableEnough([Cable]));
        Assert.True(NetworkLink.IsCableEnough([Wifi, Cable]));
        Assert.True(NetworkLink.IsCableEnough([Other, LocalCable]));        // a virtual switch has the address of the cable
    }

    [Fact]
    public void Without_a_cable_to_the_outside_a_PC_needs_Wifi()
    {
        Assert.False(NetworkLink.IsCableEnough([]));
        Assert.False(NetworkLink.IsCableEnough([Wifi]));
        Assert.False(NetworkLink.IsCableEnough([Other]));                   // a VPN, a phone or a virtual switch
        Assert.False(NetworkLink.IsCableEnough([Wifi, LocalCable]));        // the cable only goes to a NAS or a printer
    }

    /// <summary>What there is differs from PC to PC, but Windows has to understand the question.</summary>
    [Fact]
    public void Windows_tells_what_kind_of_adapter_it_is()
    {
        var adapters = NetworkInterface.GetAllNetworkInterfaces();
        var others = adapters.Where(a => a.NetworkInterfaceType == NetworkInterfaceType.Loopback || a.Description.Contains("Bluetooth"));
        Assert.All(others, adapter => Assert.Equal(LinkKind.Other, NetworkLink.KindOf(adapter)));       // Bluetooth says it is Ethernet
        Assert.Equal(adapters.Count(a => a.OperationalStatus == OperationalStatus.Up), NetworkLink.Read().Count);
    }
}
