using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Stellwerk.Core.Pc;

/// <summary>Something that can be turned on and off as in Device Manager.</summary>
public interface IDevice
{
    /// <summary>Whether Windows may use it, also after the next restart.</summary>
    bool IsOn { get; }
    /// <summary>Whether its driver works right now.</summary>
    bool IsWorking { get; }
    /// <summary>Needs administrator rights.</summary>
    void Switch(bool on);
}

/// <summary>A device of this PC. That can also be a part of a driver, which then has a process of its own.</summary>
public sealed unsafe class Device : IDevice
{
    const uint Success = 0, NeedsRestart = 0x22;                // CONFIGRET
    const uint PresentOfKind = 0x300;                           // CM_GETIDLIST_FILTER_PRESENT and _CLASS
    const uint HardwareIds = 2, ConfigFlags = 0xB;              // CM_DRP
    const uint Disabled = 1, Started = 8;                       // CONFIGFLAG_DISABLED, DN_STARTED
    const uint WithoutDialog = 4, AlsoAfterRestart = 8;         // CM_DISABLE_UI_NOT_OK and _PERSIST
    const uint GeneralFailure = 31;
    const int Spare = 1024;                                     // for a device that is plugged in between two calls

    readonly uint _node;

    Device(uint node) => _node = node;

    /// <summary>Null when this PC does not have it.</summary>
    /// <param name="kind">The class it belongs to, as its driver says.</param>
    /// <param name="hardwareId">What it is. Its own id is different on every PC.</param>
    public static Device? Find(Guid kind, string hardwareId)
    {
        foreach (var id in IdsOf(kind.ToString("B")))
        {
            if (CM_Locate_DevNodeW(out var node, id, 0) != Success) continue;
            var device = new Device(node);
            if (device.Read(HardwareIds) is not { } ids) continue;
            if (Split(MemoryMarshal.Cast<byte, char>(ids)).Contains(hardwareId, StringComparer.OrdinalIgnoreCase)) return device;
        }
        return null;
    }

    static string[] IdsOf(string kind)
    {
        if (CM_Get_Device_ID_List_SizeW(out var length, kind, PresentOfKind) != Success) return [];
        var buffer = new char[length + Spare];
        fixed (char* start = buffer)
            return CM_Get_Device_ID_ListW(kind, start, (uint)buffer.Length, PresentOfKind) == Success ? Split(buffer) : [];
    }

    /// <summary>Windows ends each text with a zero, and the list with another one.</summary>
    static string[] Split(ReadOnlySpan<char> texts) => new string(texts).Split('\0', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Null when the device has no such property.</summary>
    byte[]? Read(uint property)
    {
        var buffer = new byte[4096];
        var length = (uint)buffer.Length;
        fixed (byte* start = buffer)
            if (CM_Get_DevNode_Registry_PropertyW(_node, property, out _, start, ref length, 0) != Success) return null;
        return buffer[..(int)length];
    }

    public bool IsOn => Read(ConfigFlags) is not { Length: >= sizeof(uint) } flags || (BitConverter.ToUInt32(flags) & Disabled) == 0;

    public bool IsWorking => CM_Get_DevNode_Status(out var status, out _, _node, 0) == Success && (status & Started) != 0;

    public void Switch(bool on)
    {
        var result = on ? CM_Enable_DevNode(_node, 0) : CM_Disable_DevNode(_node, WithoutDialog | AlsoAfterRestart);
        if (result is not (Success or NeedsRestart)) throw new Win32Exception((int)CM_MapCrToWin32Err(result, GeneralFailure));
    }

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    static extern uint CM_Get_Device_ID_List_SizeW(out uint length, string filter, uint flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    static extern uint CM_Get_Device_ID_ListW(string filter, char* buffer, uint length, uint flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    static extern uint CM_Locate_DevNodeW(out uint node, string id, uint flags);
    [DllImport("cfgmgr32.dll")]
    static extern uint CM_Get_DevNode_Registry_PropertyW(
        uint node, uint property, out uint type, byte* buffer, ref uint length, uint flags);
    [DllImport("cfgmgr32.dll")] static extern uint CM_Get_DevNode_Status(out uint status, out uint problem, uint node, uint flags);
    [DllImport("cfgmgr32.dll")] static extern uint CM_Enable_DevNode(uint node, uint flags);
    [DllImport("cfgmgr32.dll")] static extern uint CM_Disable_DevNode(uint node, uint flags);
    [DllImport("cfgmgr32.dll")] static extern uint CM_MapCrToWin32Err(uint result, uint otherwise);
}
