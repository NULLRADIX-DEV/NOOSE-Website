using NOOSE_Website.Models.People;

namespace NOOSE_Website.Models.Common;

/// <summary>One row of a list edited in place.</summary>
public sealed class ListEntry : IProfileMultiple
{
    public string MainValue { get; set; } = string.Empty;
    public string? Extra { get; set; }
}
