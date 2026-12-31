using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.People;

/// <summary>What the section "Angaben" adds, changes and removes one at a time.</summary>
public enum ThingKind
{
    Phone,
    Vehicle,
    Weapon,
    Alias,
    Location,
}

/// <summary>One stored row of a profile list; the note is a number's designation or a plate.</summary>
public sealed record ThingRow(ThingKind Kind, string Value, string? Note = null);

/// <summary>Turns a change of one row into the packed list the profile update takes.</summary>
public static class PersonThings
{
    public static IReadOnlyList<(string Key, string Label)> Kinds { get; } =
    [
        (nameof(ThingKind.Phone), "Telefon"), (nameof(ThingKind.Vehicle), "Fahrzeug"),
        (nameof(ThingKind.Weapon), "Waffe"), (nameof(ThingKind.Alias), "Deckname"),
    ];

    public static PersonField Field(ThingKind kind) => kind switch
    {
        ThingKind.Phone => PersonField.PhoneNumbers,
        ThingKind.Vehicle => PersonField.Vehicles,
        ThingKind.Weapon => PersonField.Weapons,
        ThingKind.Location => PersonField.Locations,
        _ => PersonField.Aliases,
    };

    /// <summary>Label of the second field; null where none is stored.</summary>
    public static string? NoteLabel(ThingKind kind) => kind switch
    {
        ThingKind.Phone => "Bezeichnung (optional)",
        ThingKind.Vehicle => "Kennzeichen (optional)",
        ThingKind.Location => "Anmerkung (optional)",
        _ => null,
    };

    /// <summary>The loaded rows in the order of the list: vehicles, phones, weapons, aliases.</summary>
    public static List<ThingRow> Rows(Person person)
        =>
        [
            .. person.Vehicles.Select(v => new ThingRow(ThingKind.Vehicle, v.Designation, v.LicensePlate)),
            .. person.PhoneNumbers.Select(p => new ThingRow(ThingKind.Phone, p.Number, p.Designation)),
            .. person.Weapons.Select(w => new ThingRow(ThingKind.Weapon, w.Text)),
            .. person.Aliases.Select(a => new ThingRow(ThingKind.Alias, a.AliasName)),
        ];

    /// <summary>The known places, in the order of the list; they have a section of their own.</summary>
    public static List<ThingRow> Places(Person person)
        => person.Locations.Select(l => new ThingRow(ThingKind.Location, l.Text, l.Note)).ToList();

    public static bool Holds(string? packed, string value)
        => FieldList.Unpack(packed).Any(r => string.Equals(r.Main, value.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>The list with one row added, replaced or removed.</summary>
    public static string? Change(string? packed, ThingRow? old, ThingRow? next)
    {
        var rows = FieldList.Unpack(packed);
        if (old is not null)
        {
            var at = rows.FindIndex(r => r.Main == old.Value.Trim() && r.Extra == old.Note.TrimToNull());
            if (at >= 0)
            {
                rows.RemoveAt(at);
            }
        }
        if (next is not null)
        {
            rows.Add((next.Value.Trim(), NoteLabel(next.Kind) is null ? null : next.Note.TrimToNull()));
        }
        return FieldList.Pack(rows.Select(r => ((string?)r.Main, r.Extra)));
    }
}
