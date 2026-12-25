using System.Runtime.InteropServices;
using System.Security;

namespace Stellwerk.Core.Pc;

/// <summary>A scheduled task that runs the installed app.</summary>
/// <param name="trigger">The trigger as task XML, or "" for a task that only runs on request.</param>
/// <param name="whenBusy">What happens if it is started while it still runs: Queue or IgnoreNew.</param>
/// <param name="minutes">When Windows ends it if it has not finished.</param>
/// <param name="userId">Runs with the normal rights of this user, while they are signed in. Null = as SYSTEM.</param>
public sealed class ScheduledTask(
    string name, string arguments, string description, string trigger, string whenBusy, int minutes = 4, string? userId = null)
{
    const int CreateOrUpdate = 6, WhileSignedIn = 3, ServiceAccount = 5;
    /// <summary>Users may read and start the task, but only administrators may change it.</summary>
    const string Rights = "D:P(A;;FA;;;BA)(A;;FA;;;SY)(A;;GRGX;;;BU)";

    public bool IsEnabled
    {
        get
        {
            try { return Folder().GetTask(name).Enabled; }
            catch (Exception e) when (e is FileNotFoundException or COMException or UnauthorizedAccessException) { return false; }
        }
    }

    /// <summary>True when it starts for this user, and not only for another one of this PC.</summary>
    public bool IsEnabledFor(string user) => IsEnabled && ((string)Folder().GetTask(name).Xml).Contains($"<UserId>{user}</UserId>");

    public void Run(string argument) => Folder().GetTask(name).Run(argument);

    public void Delete()
    {
        try
        {
            var folder = Folder();
            folder.GetTask(name).Stop(0);       // a run that is still going would keep the files of the app in use
            folder.DeleteTask(name, 0);
        }
        catch (FileNotFoundException) { /* there is none */ }
    }

    public void Register(string program)
    {
        // Nobody but an administrator may decide what runs as SYSTEM or by itself, so the program must sit where only they can replace it.
        var safe = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) + Path.DirectorySeparatorChar;
        if (!Path.GetFullPath(program).StartsWith(safe, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("This only works with the installed app. Install Stellwerk first.");
        var logon = userId is null ? ServiceAccount : WhileSignedIn;
        Folder().RegisterTask(name, Xml(program), CreateOrUpdate, userId ?? "SYSTEM", null, logon, Rights);
    }

    public string Xml(string program) => $"""
        <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
          <RegistrationInfo><Author>Stellwerk</Author><Description>{SecurityElement.Escape(description)}</Description></RegistrationInfo>
          <Triggers>{trigger}</Triggers>
          <Principals><Principal id="A">{Principal}</Principal></Principals>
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

    string Principal => userId is null
        ? "<UserId>S-1-5-18</UserId><RunLevel>HighestAvailable</RunLevel>"
        : $"<UserId>{SecurityElement.Escape(userId)}</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel>";

    static dynamic Folder()
    {
        dynamic scheduler = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!;
        scheduler.Connect();
        return scheduler.GetFolder(@"\");
    }
}
