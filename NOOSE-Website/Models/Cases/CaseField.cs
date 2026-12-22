using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Cases;

/// <summary>Fields of a case that can be changed one at a time.</summary>
public enum CaseField
{
    Title,
    Type,
    Status,
    Description,
    Summary,
    ClosingNote,
    SecrecyLevel,
}

/// <summary>German labels of case fields.</summary>
public static class CaseFieldDisplay
{
    public static string Label(CaseField field) => field switch
    {
        CaseField.Title => "Titel",
        CaseField.Type => "Typ",
        CaseField.Status => "Status",
        CaseField.Description => "Sachverhalt / Beschreibung",
        CaseField.Summary => "Aktueller Stand",
        CaseField.ClosingNote => "Abschlussvermerk",
        CaseField.SecrecyLevel => "Freigabestufe",
        _ => field.ToString(),
    };
}

/// <summary>Canonical string form of case fields, comparable between loaded and stored.</summary>
public static class CaseFieldFormat
{
    public static IReadOnlyList<CaseField> All { get; } = Enum.GetValues<CaseField>();

    public static string? Of(CaseField field, CaseInput i) => field switch
    {
        CaseField.Title => InlineEditingRules.Normalize(i.Title),
        CaseField.Type => InlineEditingRules.Normalize(i.Type),
        CaseField.Status => i.Status.ToString(),
        CaseField.Description => InlineEditingRules.Normalize(i.Description),
        CaseField.Summary => InlineEditingRules.Normalize(i.Summary),
        CaseField.ClosingNote => InlineEditingRules.Normalize(i.ClosingNote),
        CaseField.SecrecyLevel => i.SecrecyLevel?.ToString(),
        _ => throw new ArgumentOutOfRangeException(nameof(field)),
    };

    /// <summary>Writes a canonical value into the form model; throws on unparsable input.</summary>
    public static void Set(CaseInput i, CaseField field, string? value)
    {
        var text = InlineEditingRules.Normalize(value);
        switch (field)
        {
            case CaseField.Title: i.Title = text ?? string.Empty; break;
            case CaseField.Type: i.Type = text; break;
            case CaseField.Status: i.Status = InlineEditingRules.ParseEnum<CaseStatus>(text); break;
            case CaseField.Description: i.Description = text; break;
            case CaseField.Summary: i.Summary = text; break;
            case CaseField.ClosingNote: i.ClosingNote = text; break;
            case CaseField.SecrecyLevel: i.SecrecyLevel = text is null ? null : InlineEditingRules.ParseEnum<DocumentClassification>(text); break;
            default: throw new ArgumentOutOfRangeException(nameof(field));
        }
    }

    /// <summary>Longest text a field takes; null when it is no text.</summary>
    public static int? MaxLength(CaseField field) => field switch
    {
        CaseField.Title => 200,
        CaseField.Type => 100,
        CaseField.Description or CaseField.Summary or CaseField.ClosingNote => 4000,
        _ => null,
    };

    /// <summary>Untouched fields take the fresh value, own edits stay.</summary>
    public static void Rebase(CaseInput input, CaseInput loaded, CaseInput fresh)
    {
        foreach (var field in All.Where(f => Of(f, input) == Of(f, loaded)))
        {
            Set(input, field, Of(field, fresh));
        }
    }
}
