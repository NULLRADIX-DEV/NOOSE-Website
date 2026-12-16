using NOOSE_Website.Data.Entities.Factions;

namespace NOOSE_Website.Models.Records;

/// <summary>The long-text and stock part of a faction record, loaded after the head.</summary>
public sealed record FactionBody(string? Estate, string? Targets, string? Description, List<FactionRank> Ranks,
    List<FactionWeaponStock> WeaponStock, List<FactionInventory> Inventory);

/// <summary>The long-text part of a person group record, loaded after the head.</summary>
public sealed record PersonGroupBody(string? Targets, string? Description);

/// <summary>The long-text part of a party record, loaded after the head.</summary>
public sealed record PartyBody(string? Targets, string? Description, string? Remarks);
