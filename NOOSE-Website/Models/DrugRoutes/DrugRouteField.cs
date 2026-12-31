using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.DrugRoutes;

/// <summary>Fields of a drug route that can be changed one at a time.</summary>
public enum DrugRouteField
{
    Designation,
    Substance,
    Category,
    Description,
    Findings,
    Remarks,
    Faction,
    SecrecyLevel,
}

/// <summary>German labels of drug route fields.</summary>
public static class DrugRouteFieldDisplay
{
    public static string Label(DrugRouteField field) => field switch
    {
        DrugRouteField.Designation => "Bezeichnung",
        DrugRouteField.Substance => "Ware",
        DrugRouteField.Category => "Kategorie",
        DrugRouteField.Description => "Beschreibung",
        DrugRouteField.Findings => "Erkenntnisse",
        DrugRouteField.Remarks => "Bemerkungen",
        DrugRouteField.Faction => "Fraktion",
        DrugRouteField.SecrecyLevel => "Freigabestufe",
        _ => field.ToString(),
    };
}

/// <summary>Canonical string form of drug route fields, comparable between loaded and stored.</summary>
public static class DrugRouteFieldFormat
{
    public static IReadOnlyList<DrugRouteField> All { get; } = Enum.GetValues<DrugRouteField>();

    public static string? Of(DrugRouteField field, DrugRouteInput i) => field switch
    {
        DrugRouteField.Designation => InlineEditingRules.Normalize(i.Designation),
        DrugRouteField.Substance => InlineEditingRules.Normalize(i.Substance),
        DrugRouteField.Category => InlineEditingRules.Normalize(i.CategoryId),
        DrugRouteField.Description => InlineEditingRules.Normalize(i.Description),
        DrugRouteField.Findings => InlineEditingRules.Normalize(i.Findings),
        DrugRouteField.Remarks => InlineEditingRules.Normalize(i.Remarks),
        DrugRouteField.Faction => InlineEditingRules.Normalize(i.FactionId),
        DrugRouteField.SecrecyLevel => i.SecrecyLevel?.ToString(),
        _ => throw new ArgumentOutOfRangeException(nameof(field)),
    };

    /// <summary>Writes a canonical value into the form model; throws on unparsable input.</summary>
    public static void Set(DrugRouteInput i, DrugRouteField field, string? value)
    {
        var text = InlineEditingRules.Normalize(value);
        switch (field)
        {
            case DrugRouteField.Designation: i.Designation = text ?? string.Empty; break;
            case DrugRouteField.Substance: i.Substance = text; break;
            case DrugRouteField.Category: i.CategoryId = text; break;
            case DrugRouteField.Description: i.Description = text; break;
            case DrugRouteField.Findings: i.Findings = text; break;
            case DrugRouteField.Remarks: i.Remarks = text; break;
            case DrugRouteField.Faction: i.FactionId = text; break;
            case DrugRouteField.SecrecyLevel: i.SecrecyLevel = text is null ? null : InlineEditingRules.ParseEnum<DocumentClassification>(text); break;
            default: throw new ArgumentOutOfRangeException(nameof(field));
        }
    }

    /// <summary>Longest text a field takes; null when it is no text.</summary>
    public static int? MaxLength(DrugRouteField field) => field switch
    {
        DrugRouteField.Designation => 200,
        DrugRouteField.Substance => 100,
        DrugRouteField.Description => 4000,
        DrugRouteField.Findings => 8000,
        DrugRouteField.Remarks => 2000,
        _ => null,
    };

    /// <summary>Untouched fields take the fresh value, own edits stay.</summary>
    public static void Rebase(DrugRouteInput input, DrugRouteInput loaded, DrugRouteInput fresh)
    {
        foreach (var field in All.Where(f => Of(f, input) == Of(f, loaded)))
        {
            Set(input, field, Of(field, fresh));
            if (field == DrugRouteField.Faction)
            {
                input.FactionName = fresh.FactionName;
            }
        }
    }
}
