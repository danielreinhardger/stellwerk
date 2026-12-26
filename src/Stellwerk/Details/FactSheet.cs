using Stellwerk.Common;

namespace Stellwerk.Details;

/// <summary>The details of one entry, line by line. What is not known is left out.</summary>
sealed partial class FactSheet : List<Fact>
{
    public void Add(string label, string? text)
    {
        if (!string.IsNullOrEmpty(text)) Add(new(label, text));
    }
}
