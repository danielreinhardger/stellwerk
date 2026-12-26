using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Stellwerk.Core.Pc;
using Bstr = System.Runtime.InteropServices.Marshalling.BStrStringMarshaller;

namespace Stellwerk.Core.Updates;

// The parts of Windows Update that Stellwerk calls, as Windows defines them. Windows finds a function by its position: the order must stay,
// and an interface may only end early, never leave one out. Ids and order come from wuapi.h in the Windows SDK. IUpdate has to be complete,
// because IUpdate2 and IUpdate3 go on behind it. What Stellwerk does not call has a number of the right size instead of the real type, or
// a pointer to where a larger answer would go.

[GeneratedComInterface(StringMarshalling = StringMarshalling.Custom, StringMarshallingCustomType = typeof(Bstr))]
[Guid("816858a4-260d-4260-933a-2585f1abc76b")]
partial interface IUpdateSession : IDispatch
{
    /// <summary>UpdateSession, also known as Microsoft.Update.Session.</summary>
    static readonly Guid Kind = new("4cb43d7f-7eee-4906-8698-60da1c38f2fe");

    string GetClientApplicationId();
    void SetClientApplicationId(string value);
    short GetReadOnly();
    nint GetWebProxy();
    void SetWebProxy(nint value);
    IUpdateSearcher CreateUpdateSearcher();
}

[GeneratedComInterface(StringMarshalling = StringMarshalling.Custom, StringMarshallingCustomType = typeof(Bstr))]
[Guid("8f45abf1-f9ae-4b95-a933-f0f66e5056ea")]
partial interface IUpdateSearcher : IDispatch
{
    short GetCanAutomaticallyUpgradeService();
    void SetCanAutomaticallyUpgradeService(short value);
    string GetClientApplicationId();
    void SetClientApplicationId(string value);
    short GetIncludePotentiallySupersededUpdates();
    void SetIncludePotentiallySupersededUpdates(short value);
    int GetServerSelection();
    void SetServerSelection(int value);
    nint BeginSearch(string criteria, nint onCompleted, [MarshalUsing(typeof(Variant))] string? state);
    nint EndSearch(nint job);
    string EscapeString(string text);
    nint QueryHistory(int start, int count);
    ISearchResult Search(string criteria);
}

[GeneratedComInterface, Guid("d40cff62-e08c-4498-941a-01e25f0fd33c")]
partial interface ISearchResult : IDispatch
{
    int GetResultCode();
    nint GetRootCategories();
    IUpdateCollection GetUpdates();
}

[GeneratedComInterface, Guid("07f7438c-7709-4ca5-b518-91279288134e")]
partial interface IUpdateCollection : IDispatch
{
    IUpdate GetItem(int index);
    void SetItem(int index, nint value);
    nint GetNewEnum();
    int GetCount();
}

[GeneratedComInterface(StringMarshalling = StringMarshalling.Custom, StringMarshallingCustomType = typeof(Bstr))]
[Guid("6a92b07a-d821-4682-b423-5c805022cc4d")]
partial interface IUpdate : IDispatch
{
    string GetTitle();
    short GetAutoSelectOnWebSites();
    nint GetBundledUpdates();
    short GetCanRequireSource();
    nint GetCategories();
    void GetDeadline(nint value);
    short GetDeltaCompressedContentAvailable();
    short GetDeltaCompressedContentPreferred();
    string GetDescription();
    short GetEulaAccepted();
    string GetEulaText();
    string GetHandlerId();
    IUpdateIdentity GetIdentity();
    nint GetImage();
    nint GetInstallationBehavior();
    short GetIsBeta();
    short GetIsDownloaded();
    short GetIsHidden();
    void SetIsHidden(short value);
    short GetIsInstalled();
    short GetIsMandatory();
    short GetIsUninstallable();
    nint GetLanguages();
    double GetLastDeploymentChangeTime();
    void GetMaxDownloadSize(nint value);
    void GetMinDownloadSize(nint value);
    nint GetMoreInfoUrls();
    string GetMsrcSeverity();
    int GetRecommendedCpuSpeed();
    int GetRecommendedHardDiskSpace();
    int GetRecommendedMemory();
    string GetReleaseNotes();
    nint GetSecurityBulletinIds();
    nint GetSupersededUpdateIds();
    string GetSupportUrl();
    int GetKind();
    string GetUninstallationNotes();
    nint GetUninstallationBehavior();
    nint GetUninstallationSteps();
    nint GetKbArticleIds();
    void AcceptEula();
    int GetDeploymentAction();
    void CopyFromCache(string path, short extractCabFiles);
    int GetDownloadPriority();
    nint GetDownloadContents();
}

[GeneratedComInterface(StringMarshalling = StringMarshalling.Custom, StringMarshallingCustomType = typeof(Bstr))]
[Guid("144fe9b0-d23d-4a8b-8634-fb4457533b7a")]
partial interface IUpdate2 : IUpdate
{
    short GetRebootRequired();
    short GetIsPresent();
    nint GetCveIds();
    void CopyToCache(nint files);
}

[GeneratedComInterface(StringMarshalling = StringMarshalling.Custom, StringMarshallingCustomType = typeof(Bstr))]
[Guid("112eda6b-95b3-476f-9d90-aee82c6b8181")]
partial interface IUpdate3 : IUpdate2
{
    [return: MarshalAs(UnmanagedType.VariantBool)] bool GetBrowseOnly();
}

[GeneratedComInterface(StringMarshalling = StringMarshalling.Custom, StringMarshallingCustomType = typeof(Bstr))]
[Guid("46297823-9940-4c09-aed9-cd3ea6d05968")]
partial interface IUpdateIdentity : IDispatch
{
    int GetRevisionNumber();
    string GetUpdateId();
}

[GeneratedComInterface(StringMarshalling = StringMarshalling.Custom, StringMarshallingCustomType = typeof(Bstr))]
[Guid("ade87bf7-7b56-4275-8fab-b9b0e591844b")]
partial interface ISystemInformation : IDispatch
{
    /// <summary>SystemInformation, also known as Microsoft.Update.SystemInfo.</summary>
    static readonly Guid Kind = new("c01b9ba0-bea7-41ba-b604-d0a36f469133");

    string GetOemHardwareSupportLink();
    [return: MarshalAs(UnmanagedType.VariantBool)] bool GetRebootRequired();
}
