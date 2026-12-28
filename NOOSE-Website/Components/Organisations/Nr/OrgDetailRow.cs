namespace NOOSE_Website.Components.Organisations.Nr;

/// <summary>One short value of "Stammdaten".</summary>
/// <param name="Field">Field behind the value; null cannot be changed.</param>
/// <param name="Choices">Set where the value is picked from a list.</param>
/// <param name="Optional">The value may be emptied.</param>
/// <param name="WritersOnly">Left out for who only reads.</param>
public sealed record OrgDetailRow<TField>(TField? Field, string Label, string? Value,
    IReadOnlyList<(string Key, string Label)>? Choices = null, bool Optional = true, bool WritersOnly = false)
    where TField : struct, Enum;

/// <summary>One long text of "Stammdaten".</summary>
public sealed record OrgText<TField>(TField Field, string? Value) where TField : struct, Enum;
