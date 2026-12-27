using System.Collections.Frozen;

namespace NOOSE_Website.Navigation;

/// <summary>Pages that show the quick create button.</summary>
public static class QuickCreateRules
{
    /// <summary>Record types with a quick create entry, each with its list route.</summary>
    public static readonly IReadOnlyList<string> Types = ["personen", "fraktionen", "vorgaenge", "operationen"];

    private static readonly FrozenSet<string> TypeSet = Types.ToFrozenSet(StringComparer.Ordinal);

    // not records
    private static readonly FrozenSet<string> NotRecords = new[] { "neu", "papierkorb", "zusammenfuehren" }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>True on list and record pages of the four types, never editors or print.</summary>
    public static bool Shows(string? path)
    {
        var clean = (path ?? string.Empty).Split('?')[0].Split('#')[0].Trim('/').ToLowerInvariant();
        var parts = clean.Split('/');
        return parts.Length switch
        {
            1 => TypeSet.Contains(parts[0]),
            2 => TypeSet.Contains(parts[0]) && parts[1].Length > 0 && !NotRecords.Contains(parts[1]),
            _ => false,
        };
    }
}
