namespace NOOSE_Website.Models.Factions;

/// <summary>When the faction editor holds something worth keeping, and what it needs to save.</summary>
public static class FactionEditorRules
{
    public const string NameMissing = Organisations.OrgEditorRules.NameMissing;

    public static string? NameProblem(FactionInput input)
        => string.IsNullOrWhiteSpace(input.Name) ? NameMissing : null;

    public static bool IsDirty(FactionInput input, FactionInput loaded)
        => FactionFieldFormat.All.Any(f => FactionFieldFormat.Of(f, input) != FactionFieldFormat.Of(f, loaded))
            || input.Classification != loaded.Classification
            || input.Members.Count != loaded.Members.Count;
}
