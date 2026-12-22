using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Parties;

/// <summary>Fields of a party that can be changed one at a time.</summary>
public enum PartyField
{
    Name,
    Targets,
    Description,
    Remarks,
    SecrecyLevel,
}

/// <summary>German labels of party fields.</summary>
public static class PartyFieldDisplay
{
    public static string Label(PartyField field) => field switch
    {
        PartyField.Name => "Name",
        PartyField.Targets => "Ziele",
        PartyField.Description => "Beschreibung",
        PartyField.Remarks => "Bemerkungen",
        PartyField.SecrecyLevel => "Freigabestufe",
        _ => field.ToString(),
    };
}

/// <summary>Canonical string form of party fields, comparable between loaded and stored.</summary>
public static class PartyFieldFormat
{
    public static IReadOnlyList<PartyField> All { get; } = Enum.GetValues<PartyField>();

    public static string? Of(PartyField field, PartyInput i) => field switch
    {
        PartyField.Name => InlineEditingRules.Normalize(i.Name),
        PartyField.Targets => InlineEditingRules.Normalize(i.Targets),
        PartyField.Description => InlineEditingRules.Normalize(i.Description),
        PartyField.Remarks => InlineEditingRules.Normalize(i.Remarks),
        PartyField.SecrecyLevel => i.SecrecyLevel?.ToString(),
        _ => throw new ArgumentOutOfRangeException(nameof(field)),
    };

    /// <summary>Writes a canonical value into the form model; throws on unparsable input.</summary>
    public static void Set(PartyInput i, PartyField field, string? value)
    {
        var text = InlineEditingRules.Normalize(value);
        switch (field)
        {
            case PartyField.Name: i.Name = text ?? string.Empty; break;
            case PartyField.Targets: i.Targets = text; break;
            case PartyField.Description: i.Description = text; break;
            case PartyField.Remarks: i.Remarks = text; break;
            case PartyField.SecrecyLevel: i.SecrecyLevel = text is null ? null : InlineEditingRules.ParseEnum<DocumentClassification>(text); break;
            default: throw new ArgumentOutOfRangeException(nameof(field));
        }
    }

    /// <summary>Longest text a field takes; null when it is no text.</summary>
    public static int? MaxLength(PartyField field) => field switch
    {
        PartyField.Name => 200,
        PartyField.Targets or PartyField.Description or PartyField.Remarks => 2000,
        _ => null,
    };

    /// <summary>Untouched fields take the fresh value, own edits stay.</summary>
    public static void Rebase(PartyInput input, PartyInput loaded, PartyInput fresh)
    {
        foreach (var field in All.Where(f => Of(f, input) == Of(f, loaded)))
        {
            Set(input, field, Of(field, fresh));
        }
    }
}
