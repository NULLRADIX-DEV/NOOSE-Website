using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.People;

/// <summary>Fields of a person that can be changed one at a time; a list counts as one field.</summary>
public enum PersonField
{
    Name,
    Description,
    LifeStatus,
    SecrecyLevel,
    Aliases,
    PhoneNumbers,
    Vehicles,
    Locations,
    Weapons,
    Look,
}

/// <summary>German label of a person field.</summary>
public static class PersonFieldDisplay
{
    public static string Label(PersonField field) => field switch
    {
        PersonField.Name => "Name",
        PersonField.Description => "Beschreibung",
        PersonField.LifeStatus => "Lebensstatus",
        PersonField.SecrecyLevel => "Freigabestufe",
        PersonField.Aliases => "Aliasse",
        PersonField.PhoneNumbers => "Telefonnummern",
        PersonField.Vehicles => "Fahrzeuge",
        PersonField.Locations => "Bekannte Orte",
        PersonField.Weapons => "Waffen",
        PersonField.Look => "Aussehen",
        _ => field.ToString(),
    };
}

/// <summary>Canonical string form of person fields, comparable between loaded and stored.</summary>
public static class PersonFieldFormat
{
    public static IReadOnlyList<PersonField> All { get; } = Enum.GetValues<PersonField>();

    public static string? Of(PersonField field, PersonInput i) => field switch
    {
        PersonField.Name => InlineEditingRules.Normalize(i.Name),
        PersonField.Description => InlineEditingRules.Normalize(i.Description),
        PersonField.LifeStatus => i.LifeStatus.ToString(),
        PersonField.SecrecyLevel => i.SecrecyLevel?.ToString(),
        PersonField.Aliases => FieldList.Pack(i.Aliases.Select(a => ((string?)a.AliasName, (string?)null))),
        // number is required
        PersonField.PhoneNumbers => FieldList.Pack(i.PhoneNumbers.Where(p => !string.IsNullOrWhiteSpace(p.Number)).Select(p => ((string?)p.Number, p.Designation))),
        PersonField.Vehicles => FieldList.Pack(i.Vehicles.Select(v => ((string?)v.Designation, v.LicensePlate))),
        PersonField.Locations => FieldList.Pack(i.Locations.Where(l => !string.IsNullOrWhiteSpace(l.Text)).Select(l => ((string?)l.Text, l.Note))),
        PersonField.Weapons => FieldList.Pack(i.Weapons.Select(w => ((string?)w.Text, (string?)null))),
        PersonField.Look => PersonLook.Stored(i.Look),
        _ => throw new ArgumentOutOfRangeException(nameof(field)),
    };

    /// <summary>Writes a canonical value into the form model; throws on unparsable input.</summary>
    public static void Set(PersonInput i, PersonField field, string? value)
    {
        var text = InlineEditingRules.Normalize(value);
        switch (field)
        {
            case PersonField.Name: i.Name = text ?? string.Empty; break;
            case PersonField.Description: i.Description = text; break;
            case PersonField.LifeStatus: i.LifeStatus = InlineEditingRules.ParseEnum<LifeStatus>(text); break;
            case PersonField.SecrecyLevel: i.SecrecyLevel = text is null ? null : InlineEditingRules.ParseEnum<DocumentClassification>(text); break;
            case PersonField.Aliases: i.Aliases = FieldList.Unpack(text).Select(r => new AliasInput { AliasName = r.Main }).ToList(); break;
            case PersonField.PhoneNumbers: i.PhoneNumbers = FieldList.Unpack(text).Select(r => new PhoneInput { Number = r.Main, Designation = r.Extra }).ToList(); break;
            case PersonField.Vehicles: i.Vehicles = FieldList.Unpack(text).Select(r => new VehicleInput { Designation = r.Main, LicensePlate = r.Extra }).ToList(); break;
            case PersonField.Locations: i.Locations = FieldList.Unpack(text).Select(r => new LocationInput { Text = r.Main, Note = r.Extra }).ToList(); break;
            case PersonField.Weapons: i.Weapons = FieldList.Unpack(text).Select(r => new WeaponInput { Text = r.Main }).ToList(); break;
            case PersonField.Look: i.Look = PersonLook.Parse(text); break;
            default: throw new ArgumentOutOfRangeException(nameof(field));
        }
    }

    /// <summary>Untouched fields take the fresh value, own edits stay.</summary>
    public static void Rebase(PersonInput input, PersonInput loaded, PersonInput fresh)
    {
        foreach (var field in All.Where(f => Of(f, input) == Of(f, loaded)))
        {
            Set(input, field, Of(field, fresh));
        }
    }
}
