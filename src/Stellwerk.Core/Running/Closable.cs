using Stellwerk.Core.Pc;
using Stellwerk.Core.Services;

namespace Stellwerk.Core.Running;

/// <summary>What Stellwerk can close by itself after each start: everything on its lists whose use can be judged.</summary>
public static class Closable
{
    static readonly Dictionary<string, ServiceRule> Services =
        ServiceCatalog.Default.OnDemand.ToDictionary(KeyOf, StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string, ProgramRule> Programs =
        ProgramCatalog.Rules.ToDictionary(KeyOf, StringComparer.OrdinalIgnoreCase);

    // The keys are stored with the user's choice, so they have to stay as they are.
    public static string KeyOf(ServiceRule rule) => "service:" + rule.Name;
    public static string KeyOf(ProgramRule rule) => "program:" + rule.Process + (rule.CommandLine is null ? "" : ":" + rule.CommandLine);

    /// <summary>Null when it is no longer on a list.</summary>
    public static string? NameOf(string key)
    {
        if (Programs.TryGetValue(key, out var program)) return program.Name;
        return Services.TryGetValue(key, out var service) ? service.Title ?? WindowsServices.DisplayName(service.Name) : null;
    }
}
