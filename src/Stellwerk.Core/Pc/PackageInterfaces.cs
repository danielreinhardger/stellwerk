using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Stellwerk.Core.Pc;

// The parts of the Windows packaging API that Stellwerk calls, as Windows defines them. The usual way is a library by Microsoft, but
// that one takes 27 MB. Windows finds a function by its position: the order must stay, and an interface may only end early, never leave
// one out. Ids and order come from Windows.ApplicationModel and Windows.Management.Deployment in the metadata of the Windows SDK.

[GeneratedComInterface, Guid("af86e2e0-b12d-4c6a-9c5a-d7aa65101e90")]
partial interface IInspectable
{
    void GetIids(out uint count, out nint ids);
    nint GetRuntimeClassName();
    int GetTrustLevel();
}

[GeneratedComInterface, Guid("9a7d4b65-5e8f-4fc7-a2e5-7f6925cb8b53")]
partial interface IPackageManager : IInspectable
{
    nint AddPackage(nint uri, nint dependencies, uint options);
    nint UpdatePackage(nint uri, nint dependencies, uint options);
    IDeployment RemovePackage([MarshalUsing(typeof(HString))] string fullName);
    nint StagePackage(nint uri, nint dependencies);
    nint RegisterPackage(nint uri, nint dependencies, uint options);
    IPackages FindPackages();
    IPackages FindPackagesForUser([MarshalUsing(typeof(HString))] string user);
    nint FindPackages([MarshalUsing(typeof(HString))] string name, [MarshalUsing(typeof(HString))] string publisher);
    nint FindPackagesForUser(nint user, nint name, nint publisher);
    nint FindUsers(nint fullName);
    void SetPackageState(nint fullName, int state);
    nint FindPackage(nint fullName);
    nint CleanupPackageForUser(nint name, nint user);
    nint FindPackages(nint family);
    IPackages FindPackagesForUser([MarshalUsing(typeof(HString))] string user, [MarshalUsing(typeof(HString))] string family);
}

[GeneratedComInterface, Guid("711f3117-1afd-4313-978c-9bb6e1b864a7")]
partial interface IPackageManager5 : IInspectable
{
    nint AddPackage(nint uri, nint dependencies, uint options, nint volume, nint optional, nint external);
    nint StagePackage(nint uri, nint dependencies, uint options, nint volume, nint optional, nint external);
    IDeployment RegisterPackageByFamilyName(
        [MarshalUsing(typeof(HString))] string family, nint dependencies, uint options, nint volume, nint optional);
}

/// <summary>IIterable of Package.</summary>
[GeneratedComInterface, Guid("69ad6aa7-0c49-5f27-a5eb-ef4d59467b6d")]
partial interface IPackages : IInspectable
{
    IPackageIterator First();
}

/// <summary>IIterator of Package. It starts at the first one, not before it.</summary>
[GeneratedComInterface, Guid("0217f069-025c-5ee6-a87f-e782e3b623ae")]
partial interface IPackageIterator : IInspectable
{
    IPackage GetCurrent();
    [return: MarshalAs(UnmanagedType.U1)] bool GetHasCurrent();
    [return: MarshalAs(UnmanagedType.U1)] bool MoveNext();
}

[GeneratedComInterface, Guid("163c792f-bd75-413c-bf23-b1fe7b95d825")]
partial interface IPackage : IInspectable
{
    IPackageId GetId();
    nint GetInstalledLocation();
    [return: MarshalAs(UnmanagedType.U1)] bool GetIsFramework();
}

[GeneratedComInterface, Guid("a6612fb6-7688-4ace-95fb-359538e7aa01")]
partial interface IPackage2 : IInspectable
{
    [return: MarshalUsing(typeof(HString))] string GetDisplayName();
    [return: MarshalUsing(typeof(HString))] string GetPublisherDisplayName();
    [return: MarshalUsing(typeof(HString))] string GetDescription();
    nint GetLogo();
    [return: MarshalAs(UnmanagedType.U1)] bool GetIsResourcePackage();
}

[GeneratedComInterface, Guid("5f738b61-f86a-4917-93d1-f1ee9d3b35d9")]
partial interface IPackage3 : IInspectable
{
    nint GetStatus();
    /// <summary>As in a file time: steps of 100 nanoseconds since 1601.</summary>
    long GetInstalledDate();
}

[GeneratedComInterface, Guid("65aed1ae-b95b-450c-882b-6255187f397e")]
partial interface IPackage4 : IInspectable
{
    PackageSignature GetSignatureKind();
    [return: MarshalAs(UnmanagedType.U1)] bool GetIsOptional();
}

[GeneratedComInterface, Guid("2c584f7b-ce2a-4be6-a093-77cfbb2a7ea1")]
partial interface IPackage8 : IInspectable
{
    nint GetEffectiveExternalLocation();
    nint GetMachineExternalLocation();
    nint GetUserExternalLocation();
    [return: MarshalUsing(typeof(HString))] string GetInstalledPath();
    [return: MarshalUsing(typeof(HString))] string GetMutablePath();
    [return: MarshalUsing(typeof(HString))] string GetEffectivePath();
    [return: MarshalUsing(typeof(HString))] string GetEffectiveExternalPath();
    [return: MarshalUsing(typeof(HString))] string GetMachineExternalPath();
    [return: MarshalUsing(typeof(HString))] string GetUserExternalPath();
    IStreamReference GetLogo(LogoSize size);
    IAppListEntries GetAppListEntries();
}

[GeneratedComInterface, Guid("1adb665e-37c7-4790-9980-dd7ae74e8bb2")]
partial interface IPackageId : IInspectable
{
    [return: MarshalUsing(typeof(HString))] string GetName();
    PackageVersion GetVersion();
    int GetArchitecture();
    [return: MarshalUsing(typeof(HString))] string GetResourceId();
    [return: MarshalUsing(typeof(HString))] string GetPublisher();
    [return: MarshalUsing(typeof(HString))] string GetPublisherId();
    [return: MarshalUsing(typeof(HString))] string GetFullName();
    [return: MarshalUsing(typeof(HString))] string GetFamilyName();
}

/// <summary>IVectorView of AppListEntry.</summary>
[GeneratedComInterface, Guid("920c8b92-d5ef-5899-8776-2ad97aca6e1d")]
partial interface IAppListEntries : IInspectable
{
    IAppListEntry GetAt(uint index);
    uint GetSize();
}

[GeneratedComInterface, Guid("ef00f07f-2108-490a-877a-8a9f17c25fad")]
partial interface IAppListEntry : IInspectable
{
    IAppDisplayInfo GetDisplayInfo();
}

[GeneratedComInterface, Guid("1aeb1103-e4d4-41aa-a4f6-c4a276e79eac")]
partial interface IAppDisplayInfo : IInspectable
{
    [return: MarshalUsing(typeof(HString))] string GetDisplayName();
    [return: MarshalUsing(typeof(HString))] string GetDescription();
    IStreamReference GetLogo(LogoSize size);
}

[GeneratedComInterface, Guid("33ee3134-1dd6-4e3a-8067-d1c162e8642b")]
partial interface IStreamReference : IInspectable
{
    IOpeningStream OpenRead();
}

[GeneratedComInterface, Guid("00000036-0000-0000-c000-000000000046")]
partial interface IAsyncInfo : IInspectable
{
    uint GetId();
    AsyncStatus GetStatus();
}

/// <summary>IAsyncOperation of IRandomAccessStreamWithContentType.</summary>
[GeneratedComInterface, Guid("c4a57c5e-32b0-55b3-ad13-ce1c23041ed6")]
partial interface IOpeningStream : IInspectable
{
    void SetCompleted(nint handler);
    nint GetCompleted();
    IInspectable GetResults();
}

/// <summary>IAsyncOperationWithProgress of DeploymentResult and DeploymentProgress.</summary>
[GeneratedComInterface, Guid("5a97aab7-b6ea-55ac-a5dc-d5b164d94e94")]
partial interface IDeployment : IInspectable
{
    void SetProgress(nint handler);
    nint GetProgress();
    void SetCompleted(nint handler);
    nint GetCompleted();
    IDeploymentResult GetResults();
}

[GeneratedComInterface, Guid("2563b9ae-b77d-4c1f-8a7b-20e6ad515ef3")]
partial interface IDeploymentResult : IInspectable
{
    [return: MarshalUsing(typeof(HString))] string GetErrorText();
    Guid GetActivityId();
    int GetExtendedErrorCode();
}

/// <summary>IStream, as far as reading needs it.</summary>
[GeneratedComInterface, Guid("0000000c-0000-0000-c000-000000000046")]
partial interface IReadableStream
{
    unsafe void Read(byte* buffer, uint size, out uint read);
}

enum AsyncStatus { Started, Completed, Canceled, Error }

public enum PackageSignature { None, Developer, Enterprise, Store, System }

readonly record struct LogoSize(float Width, float Height);

readonly record struct PackageVersion(ushort Major, ushort Minor, ushort Build, ushort Revision);

/// <summary>Text the way the Windows Runtime passes it. Empty text is null there.</summary>
[CustomMarshaller(typeof(string), MarshalMode.Default, typeof(HString))]
static unsafe partial class HString
{
    public static nint ConvertToUnmanaged(string? text)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        Marshal.ThrowExceptionForHR(WindowsCreateString(text, (uint)text.Length, out var made));
        return made;
    }

    public static string ConvertToManaged(nint text) => new(WindowsGetStringRawBuffer(text, out var length), 0, (int)length);

    public static void Free(nint text) => WindowsDeleteString(text);

    [LibraryImport("combase.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int WindowsCreateString(string text, uint length, out nint made);
    [LibraryImport("combase.dll")] private static partial char* WindowsGetStringRawBuffer(nint text, out uint length);
    [LibraryImport("combase.dll")] private static partial int WindowsDeleteString(nint text);
}
