using Stellwerk.Core.Changes;

namespace Stellwerk.Tests.Support;

/// <summary>For tests that do not care about progress.</summary>
sealed class NoObserver : IRunObserver
{
    public static readonly NoObserver Instance = new();

    public void Log(string line) { }
    public void OnStep(ChangeItem item, string step) { }

    public static StepProgress Progress(ChangeItem item) => new(item, Instance);
}

/// <summary>Notes what a list on screen would show for each item, one after the other.</summary>
sealed class StepRecorder : IRunObserver
{
    public List<string> Steps { get; } = [];

    public void Log(string line) { }
    public void OnStep(ChangeItem item, string step) => Steps.Add($"{item.Target}:{(step == "" ? item.Status : step)}");
}
