using NOOSE_Website.Data.Entities.People;

namespace NOOSE_Website.Models.Records;

/// <summary>The long-text and child-list part of a person record, loaded after the head.</summary>
public sealed record PersonProfile(string? Description, List<PersonVehicle> Vehicles, List<PersonWeapon> Weapons,
    List<PersonLocation> Locations);

/// <summary>Threat score and confidence of a person record.</summary>
public sealed record PersonScore(int? Score, int? Confidence);
