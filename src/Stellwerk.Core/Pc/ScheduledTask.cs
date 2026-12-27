using System.Runtime.InteropServices;
using System.Security;
using System.Text.RegularExpressions;

namespace Stellwerk.Core.Pc;

/// <summary>A scheduled task that runs the installed app.</summary>
/// <param name="trigger">The trigger as task XML, or "" for a task that only runs on request.</param>
/// <param name="whenBusy">What happens if it is started while it still runs: Queue or IgnoreNew.</param>
/// <param name="minutes">When Windows ends it if it has not finished.</param>
/// <param name="userId">Runs with the normal rights of this user, while they are signed in. Null = as SYSTEM.</param>
public sealed partial class ScheduledTask(
    string name, string arguments, string description, string trigger, string whenBusy, int minutes = 4, string? userId = null)
{
    const int CreateOrUpdate = 6, WhileSignedIn = 3, ServiceAccount = 5, OwnerInformation = 1;
    const string EveryUser = "BU";

    /// <summary>Only administrators may change it. A task of one user concerns nobody else, one of Windows can be started by all.</summary>
    string Rights => $"D:P(A;;FA;;;BA)(A;;FA;;;SY)(A;;GRGX;;;{userId ?? EveryUser})";

    /// <summary>Everyone may add a task, under any name. Those of Stellwerk were added with administrator rights.</summary>
    internal static bool IsFromAdministrator(string owner) =>
        owner.StartsWith("O:BA", StringComparison.Ordinal) || owner.StartsWith("O:SY", StringComparison.Ordinal);

    public bool IsEnabled
    {
        get
        {
            try
            {
                var task = Root().GetTask(name);
                return task.GetEnabled() && IsFromAdministrator(task.GetSecurityDescriptor(OwnerInformation));
            }
            catch (Exception e) when (e is FileNotFoundException or COMException or UnauthorizedAccessException) { return false; }
        }
    }

    bool IsForeign
    {
        get
        {
            try { return !IsFromAdministrator(Root().GetTask(name).GetSecurityDescriptor(OwnerInformation)); }
            catch (FileNotFoundException) { return false; }
        }
    }

    /// <summary>The id of the user it runs for. Null when there is no such task, or this user may not know about it.</summary>
    public string? Owner => IsEnabled ? OwnerIn(Root().GetTask(name).GetXml()) : null;

    /// <summary>
    /// Read from the text, because the object of the task has the name of the user there, and names can change. Windows writes the text
    /// itself, so it always looks like this. A library for XML would make the program 1.5 MB larger.
    /// </summary>
    internal static string? OwnerIn(string xml) => Principal().Match(xml) is { Success: true } found ? found.Groups[1].Value : null;

    [GeneratedRegex(@"<Principals>\s*<Principal\b[^>]*>(?:(?!</Principal>).)*?<UserId>([^<]*)</UserId>", RegexOptions.Singleline)]
    private static partial Regex Principal();

    public void Run(string argument)
    {
        try { Root().GetTask(name).Run(argument); }
        catch (Exception e) when (ComClass.Explain(e) is { } explained) { throw explained; }
    }

    public void Delete()
    {
        try
        {
            var folder = Root();
            folder.GetTask(name).Stop(0);       // a run that is still going would keep the files of the app in use
            folder.DeleteTask(name, 0);
        }
        catch (FileNotFoundException) { /* there is none */ }
        catch (Exception e) when (ComClass.Explain(e) is { } explained) { throw explained; }
    }

    public void Register(string program)
    {
        // Nobody but an administrator may decide what runs as SYSTEM or by itself, so the program must sit where only they can replace it.
        var safe = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) + Path.DirectorySeparatorChar;
        if (!Path.GetFullPath(program).StartsWith(safe, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("This only works with the installed app. Install Stellwerk first.");
        if (IsForeign) Delete();        // replacing it would leave it to whoever added it
        var logon = userId is null ? ServiceAccount : WhileSignedIn;
        try { Root().RegisterTask(name, Xml(program), CreateOrUpdate, userId ?? "SYSTEM", null, logon, Rights); }
        catch (Exception e) when (ComClass.Explain(e) is { } explained) { throw explained; }
    }

    public string Xml(string program) => $"""
        <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
          <RegistrationInfo><Author>Stellwerk</Author><Description>{SecurityElement.Escape(description)}</Description></RegistrationInfo>
          <Triggers>{trigger}</Triggers>
          <Principals><Principal id="A">{Who}</Principal></Principals>
          <Settings>
            <MultipleInstancesPolicy>{whenBusy}</MultipleInstancesPolicy>
            <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
            <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
            <AllowStartOnDemand>true</AllowStartOnDemand>
            <ExecutionTimeLimit>PT{minutes}M</ExecutionTimeLimit>
            <Priority>5</Priority>
          </Settings>
          <Actions Context="A">
            <Exec><Command>{SecurityElement.Escape(program)}</Command><Arguments>{SecurityElement.Escape(arguments)}</Arguments></Exec>
          </Actions>
        </Task>
        """;

    string Who => userId is null
        ? "<UserId>S-1-5-18</UserId><RunLevel>HighestAvailable</RunLevel>"
        : $"<UserId>{SecurityElement.Escape(userId)}</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel>";

    /// <summary>The top folder of the task scheduler. The path of a task can name folders below it.</summary>
    internal static ITaskFolder Root()
    {
        var scheduler = (ITaskService)ComClass.Create(ITaskService.Kind, "Schedule.Service");
        scheduler.Connect(null, null, null, null);      // this PC, as the user who runs this program
        return scheduler.GetFolder(@"\");
    }
}
