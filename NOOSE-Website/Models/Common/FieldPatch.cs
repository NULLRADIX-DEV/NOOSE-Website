namespace NOOSE_Website.Models.Common;

/// <summary>One field change: the value the editor saw and the value it wants.</summary>
public sealed record FieldPatch<TField>(TField Field, string? Expected, string? Value) where TField : struct, Enum;

/// <summary>A field someone else changed since it was loaded, with its current value.</summary>
public sealed record FieldConflict<TField>(TField Field, string? Current) where TField : struct, Enum;

/// <summary>Outcome of applying field changes; nothing was written when there are conflicts.</summary>
public sealed record FieldPatchResult<TField>(IReadOnlyList<FieldConflict<TField>> Conflicts) where TField : struct, Enum
{
    public bool Saved => Conflicts.Count == 0;

    public static FieldPatchResult<TField> Ok { get; } = new([]);
}

/// <summary>Who sees in-place editing on records; stored by name.</summary>
public enum InlineEditingMode
{
    Aus = 0,
    NurAdmins = 1,
    Alle = 2,
}
