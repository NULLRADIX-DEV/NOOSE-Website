using System.Globalization;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Groups;

/// <summary>Fields of a person group that can be changed one at a time.</summary>
public enum PersonGroupField
{
    Name,
    Kind,
    Targets,
    Description,
    EstimatedMemberCount,
    SecrecyLevel,
}

/// <summary>German labels of person group fields.</summary>
public static class PersonGroupFieldDisplay
{
    public static string Label(PersonGroupField field) => field switch
    {
        PersonGroupField.Name => "Name",
        PersonGroupField.Kind => "Kategorie",
        PersonGroupField.Targets => "Ziele",
        PersonGroupField.Description => "Beschreibung",
        PersonGroupField.EstimatedMemberCount => "Geschätzte Mitgliederzahl",
        PersonGroupField.SecrecyLevel => "Freigabestufe",
        _ => field.ToString(),
    };
}

/// <summary>Canonical string form of person group fields, comparable between loaded and stored.</summary>
public static class PersonGroupFieldFormat
{
    public static IReadOnlyList<PersonGroupField> All { get; } = Enum.GetValues<PersonGroupField>();

    public static string? Of(PersonGroupField field, PersonGroupInput i) => field switch
    {
        PersonGroupField.Name => InlineEditingRules.Normalize(i.Name),
        PersonGroupField.Kind => i.Kind.ToString(),
        PersonGroupField.Targets => InlineEditingRules.Normalize(i.Targets),
        PersonGroupField.Description => InlineEditingRules.Normalize(i.Description),
        PersonGroupField.EstimatedMemberCount => i.EstimatedMemberCount?.ToString(CultureInfo.InvariantCulture),
        PersonGroupField.SecrecyLevel => i.SecrecyLevel?.ToString(),
        _ => throw new ArgumentOutOfRangeException(nameof(field)),
    };

    /// <summary>Writes a canonical value into the form model; throws on unparsable input.</summary>
    public static void Set(PersonGroupInput i, PersonGroupField field, string? value)
    {
        var text = InlineEditingRules.Normalize(value);
        switch (field)
        {
            case PersonGroupField.Name: i.Name = text ?? string.Empty; break;
            case PersonGroupField.Kind: i.Kind = InlineEditingRules.ParseEnum<GroupsKind>(text); break;
            case PersonGroupField.Targets: i.Targets = text; break;
            case PersonGroupField.Description: i.Description = text; break;
            case PersonGroupField.EstimatedMemberCount: i.EstimatedMemberCount = InlineEditingRules.ParseCount(text); break;
            case PersonGroupField.SecrecyLevel: i.SecrecyLevel = text is null ? null : InlineEditingRules.ParseEnum<DocumentClassification>(text); break;
            default: throw new ArgumentOutOfRangeException(nameof(field));
        }
    }

    /// <summary>Longest text a field takes; null when it is no text.</summary>
    public static int? MaxLength(PersonGroupField field) => field switch
    {
        PersonGroupField.Name => 200,
        PersonGroupField.Targets or PersonGroupField.Description => 2000,
        _ => null,
    };

    /// <summary>Untouched fields take the fresh value, own edits stay.</summary>
    public static void Rebase(PersonGroupInput input, PersonGroupInput loaded, PersonGroupInput fresh)
    {
        foreach (var field in All.Where(f => Of(f, input) == Of(f, loaded)))
        {
            Set(input, field, Of(field, fresh));
        }
    }
}
