using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.People;

/// <summary>Form model for creating/editing a person; profile multi-fields use stable per-item objects for inline editing.</summary>
public class PersonInput
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public PersonLook? Look { get; set; }
    public LifeStatus LifeStatus { get; set; } = LifeStatus.Alive;
    public Classification Classification { get; set; } = Classification.Unknown;
    public string? ClassificationJustification { get; set; }
    public DocumentClassification? SecrecyLevel { get; set; }

    /// <summary>Why the secrecy level is loosened; required by the service when the audience widens.</summary>
    public string? SecrecyReason { get; set; }

    /// <summary>SAP list of the record; null leaves a stored list unchanged, an empty one is refused.</summary>
    public IReadOnlyList<string>? SapAgentIds { get; set; }

    public List<AliasInput> Aliases { get; set; } = new();
    public List<PhoneInput> PhoneNumbers { get; set; } = new();
    public List<VehicleInput> Vehicles { get; set; } = new();
    public List<LocationInput> Locations { get; set; } = new();
    public List<WeaponInput> Weapons { get; set; } = new();

    /// <summary>Form model of a stored record; an expired death counts as alive.</summary>
    public static PersonInput From(Person p) => new()
    {
        Name = p.Name,
        Description = p.Description,
        Look = PersonLook.Parse(p.Look),
        LifeStatus = LifeStatusLogic.Effective(p.LifeStatus, p.DeadUntil, DateTime.UtcNow),
        Classification = p.Classification,
        SecrecyLevel = p.SecrecyLevel,
        Aliases = p.Aliases.Select(a => new AliasInput { AliasName = a.AliasName }).ToList(),
        PhoneNumbers = p.PhoneNumbers.Select(t => new PhoneInput { Number = t.Number, Designation = t.Designation }).ToList(),
        Vehicles = p.Vehicles.Select(f => new VehicleInput { Designation = f.Designation, LicensePlate = f.LicensePlate }).ToList(),
        Locations = p.Locations.Select(o => new LocationInput { Text = o.Text, Note = o.Note }).ToList(),
        Weapons = p.Weapons.Select(w => new WeaponInput { Text = w.Text }).ToList(),
    };
}

/// <summary>Uniform view over a profile multi-field so the generic chip input can target differently-named fields; implemented explicitly to keep the original fields intact.</summary>
public interface IProfileMultiple
{
    string MainValue { get; set; }
    string? Extra { get; set; }
}

public class AliasInput
{
    public string AliasName { get; set; } = string.Empty;
}

public class PhoneInput
{
    public string Number { get; set; } = string.Empty;
    public string? Designation { get; set; }
}

public class VehicleInput : IProfileMultiple
{
    public string Designation { get; set; } = string.Empty;
    public string? LicensePlate { get; set; }

    string IProfileMultiple.MainValue { get => Designation; set => Designation = value; }
    string? IProfileMultiple.Extra { get => LicensePlate; set => LicensePlate = value; }
}

public class LocationInput : IProfileMultiple
{
    public string Text { get; set; } = string.Empty;
    public string? Note { get; set; }

    string IProfileMultiple.MainValue { get => Text; set => Text = value; }
    string? IProfileMultiple.Extra { get => Note; set => Note = value; }
}

public class WeaponInput : IProfileMultiple
{
    public string Text { get; set; } = string.Empty;

    string IProfileMultiple.MainValue { get => Text; set => Text = value; }
    string? IProfileMultiple.Extra { get => null; set { } }
}
