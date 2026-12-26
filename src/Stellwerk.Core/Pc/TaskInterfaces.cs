using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Bstr = System.Runtime.InteropServices.Marshalling.BStrStringMarshaller;

namespace Stellwerk.Core.Pc;

// The parts of the task scheduler that Stellwerk calls, as Windows defines them. Windows finds a function by its position: the order must
// stay, and an interface may only end early, never leave one out. Ids and order come from taskschd.h in the Windows SDK.

[GeneratedComInterface(StringMarshalling = StringMarshalling.Custom, StringMarshallingCustomType = typeof(Bstr))]
[Guid("2faba4c7-4da9-4013-9697-20cc3fd40f85")]
partial interface ITaskService : IDispatch
{
    /// <summary>TaskScheduler, also known as Schedule.Service.</summary>
    static readonly Guid Kind = new("0f87369f-a4e5-4cfc-bd3e-73e6154572dd");

    ITaskFolder GetFolder(string path);
    nint GetRunningTasks(int flags);
    nint NewTask(uint flags);
    void Connect(
        [MarshalUsing(typeof(Variant))] string? server, [MarshalUsing(typeof(Variant))] string? user,
        [MarshalUsing(typeof(Variant))] string? domain, [MarshalUsing(typeof(Variant))] string? password);
}

[GeneratedComInterface(StringMarshalling = StringMarshalling.Custom, StringMarshallingCustomType = typeof(Bstr))]
[Guid("8cfac062-a080-4c15-9a88-aa7c2af80dfc")]
partial interface ITaskFolder : IDispatch
{
    string GetName();
    string GetPath();
    ITaskFolder GetFolder(string path);
    nint GetFolders(int flags);
    ITaskFolder CreateFolder(string name, [MarshalUsing(typeof(Variant))] string? rights);
    void DeleteFolder(string name, int flags);
    IRegisteredTask GetTask(string path);
    nint GetTasks(int flags);
    void DeleteTask(string name, int flags);
    IRegisteredTask RegisterTask(string path, string xml, int flags,
        [MarshalUsing(typeof(Variant))] string? user, [MarshalUsing(typeof(Variant))] string? password,
        int logon, [MarshalUsing(typeof(Variant))] string? rights);
}

[GeneratedComInterface(StringMarshalling = StringMarshalling.Custom, StringMarshallingCustomType = typeof(Bstr))]
[Guid("9c86f320-dee3-4dd1-b972-a303f26b061e")]
partial interface IRegisteredTask : IDispatch
{
    string GetName();
    string GetPath();
    int GetState();
    [return: MarshalAs(UnmanagedType.VariantBool)] bool GetEnabled();
    void SetEnabled([MarshalAs(UnmanagedType.VariantBool)] bool enabled);
    /// <returns>The run, which Stellwerk does not follow.</returns>
    IDispatch Run([MarshalUsing(typeof(Variant))] string? arguments);
    nint RunEx([MarshalUsing(typeof(Variant))] string? arguments, int flags, int session, string user);
    nint GetInstances(int flags);
    double GetLastRunTime();
    int GetLastTaskResult();
    int GetNumberOfMissedRuns();
    double GetNextRunTime();
    nint GetDefinition();
    string GetXml();
    string GetSecurityDescriptor(int parts);
    void SetSecurityDescriptor(string rights, int flags);
    void Stop(int flags);
}
