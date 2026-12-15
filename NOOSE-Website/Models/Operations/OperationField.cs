using System.Globalization;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Operations;

/// <summary>Fields of an operation that can be changed one at a time.</summary>
public enum OperationField
{
    Title,
    Type,
    Status,
    Location,
    Start,
    End,
    Expiry,
    Result,
    Remarks,
    Legitimation,
    InvolvedAgencies,
    Evidence,
    SecrecyLevel,
}

/// <summary>German label of an operation field.</summary>
public static class OperationFieldDisplay
{
    public static string Label(OperationField field) => field switch
    {
        OperationField.Title => "Titel",
        OperationField.Type => "Typ",
        OperationField.Status => "Status",
        OperationField.Location => "Ort",
        OperationField.Start => "Beginn",
        OperationField.End => "Ende",
        OperationField.Expiry => "Ablauf",
        OperationField.Result => "Ergebnis",
        OperationField.Remarks => "Bemerkungen",
        OperationField.Legitimation => "Legitimation",
        OperationField.InvolvedAgencies => "Beteiligte Behörden",
        OperationField.Evidence => "Beweismittel",
        OperationField.SecrecyLevel => "VS-Stufe",
        _ => field.ToString(),
    };
}

/// <summary>Canonical string form of operation fields, so loaded and stored values compare.</summary>
public static class OperationFieldFormat
{
    public static IReadOnlyList<OperationField> All { get; } = Enum.GetValues<OperationField>();

    /// <summary>Value as stored on the record.</summary>
    public static string? Of(OperationField field, Operation o) => field switch
    {
        OperationField.Title => InlineEditingRules.Normalize(o.Title),
        OperationField.Type => InlineEditingRules.Normalize(o.Type),
        OperationField.Status => o.Status.ToString(),
        OperationField.Location => InlineEditingRules.Normalize(o.Location),
        OperationField.Start => Utc(o.Start),
        OperationField.End => Utc(o.End),
        OperationField.Expiry => InlineEditingRules.Normalize(o.Expiry),
        OperationField.Result => InlineEditingRules.Normalize(o.Result),
        OperationField.Remarks => InlineEditingRules.Normalize(o.Remarks),
        OperationField.Legitimation => InlineEditingRules.Normalize(o.Legitimation),
        OperationField.InvolvedAgencies => InlineEditingRules.Normalize(o.InvolvedAgencies),
        OperationField.Evidence => InlineEditingRules.Normalize(o.Evidence),
        OperationField.SecrecyLevel => o.SecrecyLevel.ToString(),
        _ => throw new ArgumentOutOfRangeException(nameof(field)),
    };

    /// <summary>Value as the form holds it.</summary>
    public static string? Of(OperationField field, OperationInput i) => field switch
    {
        OperationField.Title => InlineEditingRules.Normalize(i.Title),
        OperationField.Type => InlineEditingRules.Normalize(i.Type),
        OperationField.Status => i.Status.ToString(),
        OperationField.Location => InlineEditingRules.Normalize(i.Location),
        OperationField.Start => FromLocal(i.Start),
        OperationField.End => FromLocal(i.End),
        OperationField.Expiry => InlineEditingRules.Normalize(i.Expiry),
        OperationField.Result => InlineEditingRules.Normalize(i.Result),
        OperationField.Remarks => InlineEditingRules.Normalize(i.Remarks),
        OperationField.Legitimation => InlineEditingRules.Normalize(i.Legitimation),
        OperationField.InvolvedAgencies => InlineEditingRules.Normalize(i.InvolvedAgencies),
        OperationField.Evidence => InlineEditingRules.Normalize(i.Evidence),
        OperationField.SecrecyLevel => i.SecrecyLevel.ToString(),
        _ => throw new ArgumentOutOfRangeException(nameof(field)),
    };

    /// <summary>Writes a canonical value into the form model; throws on unparsable input.</summary>
    public static void Set(OperationInput i, OperationField field, string? value)
    {
        var text = InlineEditingRules.Normalize(value);
        switch (field)
        {
            case OperationField.Title: i.Title = text ?? string.Empty; break;
            case OperationField.Type: i.Type = text; break;
            case OperationField.Status: i.Status = ParseEnum<OperationStatus>(text); break;
            case OperationField.Location: i.Location = text; break;
            case OperationField.Start: i.Start = ParseLocal(text); break;
            case OperationField.End: i.End = ParseLocal(text); break;
            case OperationField.Expiry: i.Expiry = text; break;
            case OperationField.Result: i.Result = text; break;
            case OperationField.Remarks: i.Remarks = text; break;
            case OperationField.Legitimation: i.Legitimation = text; break;
            case OperationField.InvolvedAgencies: i.InvolvedAgencies = text; break;
            case OperationField.Evidence: i.Evidence = text; break;
            case OperationField.SecrecyLevel: i.SecrecyLevel = ParseEnum<DocumentClassification>(text); break;
            default: throw new ArgumentOutOfRangeException(nameof(field));
        }
    }

    /// <summary>Moves the form onto <paramref name="fresh"/>: untouched fields take its value, own edits stay.</summary>
    public static void Rebase(OperationInput input, OperationInput loaded, OperationInput fresh)
    {
        foreach (var field in All.Where(f => Of(f, input) == Of(f, loaded)))
        {
            Set(input, field, Of(field, fresh));
        }
    }

    // column holds UTC, provider may drop the kind
    private static string? Utc(DateTime? value)
        => value is { } v ? DateTime.SpecifyKind(v, DateTimeKind.Utc).ToString("o", CultureInfo.InvariantCulture) : null;

    private static string? FromLocal(DateTime? value)
        => value is { } v ? Utc(v.ToUniversalTime()) : null;

    private static DateTime? ParseLocal(string? text)
        => text is null
            ? null
            : DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsed)
                ? DateTime.SpecifyKind(parsed.ToUniversalTime(), DateTimeKind.Utc).ToLocalTime()
                : throw new ArgumentException($"„{text}“ ist kein gültiges Datum.");

    private static T ParseEnum<T>(string? text) where T : struct, Enum
        => Enum.TryParse<T>(text, ignoreCase: false, out var value) && Enum.IsDefined(value)
            ? value
            : throw new ArgumentException($"„{text}“ ist kein gültiger Wert.");
}
