using NOOSE_Website.Models.Common;

namespace NOOSE_Website.Services;

/// <summary>Shared steps of saving a record field by field.</summary>
public static class FieldPatches
{
    /// <summary>The fields that differ between the loaded form and the edited one.</summary>
    public static List<FieldPatch<TField>> Diff<TField>(IEnumerable<TField> all, Func<TField, string?> loaded, Func<TField, string?> edited)
        where TField : struct, Enum
        => all.Select(f => new FieldPatch<TField>(f, loaded(f), edited(f))).Where(p => p.Expected != p.Value).ToList();

    /// <summary>Patches whose field holds neither the value seen nor the one wanted.</summary>
    public static List<FieldConflict<TField>> Conflicts<TField>(IReadOnlyList<FieldPatch<TField>> patches, Func<TField, string?> current)
        where TField : struct, Enum
        => patches
            .Select(p => (Patch: p, Current: current(p.Field)))
            .Where(x => x.Current != InlineEditingRules.Normalize(x.Patch.Expected)
                        && x.Current != InlineEditingRules.Normalize(x.Patch.Value))
            .Select(x => new FieldConflict<TField>(x.Patch.Field, x.Current))
            .ToList();

    /// <summary>Refuses a changed text its column cannot hold.</summary>
    public static void RequireLengths<TField>(IEnumerable<FieldPatch<TField>> patches, Func<TField, int?> maxLength, Func<TField, string> label)
        where TField : struct, Enum
    {
        foreach (var patch in patches)
        {
            if (maxLength(patch.Field) is { } max && InlineEditingRules.Normalize(patch.Value) is { } text && text.Length > max)
            {
                throw new ArgumentException($"{label(patch.Field)}: höchstens {max} Zeichen, eingegeben sind {text.Length}.");
            }
        }
    }

    /// <summary>The SAP list to save; null when it equals the loaded one.</summary>
    public static IReadOnlyList<string>? ChangedSapList(IReadOnlyList<string>? edited, IReadOnlyList<string>? loaded)
        => edited is not null && loaded is not null && edited.ToHashSet(StringComparer.Ordinal).SetEquals(loaded) ? null : edited;

    /// <summary>Adds the unchanged level when only the SAP list changed.</summary>
    public static void CarryLevel<TField>(List<FieldPatch<TField>> patches, TField levelField, string? level, IReadOnlyList<string>? sapAgentIds)
        where TField : struct, Enum
    {
        if (sapAgentIds is not null && patches.All(p => !p.Field.Equals(levelField)))
        {
            patches.Add(new FieldPatch<TField>(levelField, level, level));
        }
    }
}
