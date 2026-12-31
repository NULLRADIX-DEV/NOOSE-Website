namespace NOOSE_Website.Models.Factions;

/// <summary>When the faction editor holds something worth keeping, and what it needs to save.</summary>
public static class FactionEditorRules
{
    public const string NameMissing = Organisations.OrgEditorRules.NameMissing;

    public static string? NameProblem(FactionInput input)
        => string.IsNullOrWhiteSpace(input.Name) ? NameMissing : null;

    /// <summary>A name entered twice; doubles already held stay allowed.</summary>
    public static string? RepeatedProblem(IEnumerable<string> names, IEnumerable<string> held)
    {
        var before = Count(held);
        var repeated = Count(names).FirstOrDefault(p => p.Value > 1 && p.Value > before.GetValueOrDefault(p.Key)).Key;
        return repeated is null ? null : $"{repeated} steht schon in der Liste.";
    }

    private static Dictionary<string, int> Count(IEnumerable<string> names)
        => names.Select(n => (n ?? string.Empty).Trim())
            .Where(n => n.Length > 0)
            .GroupBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);

    public static bool IsDirty(FactionInput input, FactionInput loaded)
        => FactionFieldFormat.All.Any(f => FactionFieldFormat.Of(f, input) != FactionFieldFormat.Of(f, loaded))
            || input.Classification != loaded.Classification
            || input.Members.Count != loaded.Members.Count;
}
