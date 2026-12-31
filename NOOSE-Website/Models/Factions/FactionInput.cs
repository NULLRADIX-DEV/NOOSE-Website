using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.People;

namespace NOOSE_Website.Models.Factions;

/// <summary>Create/edit faction input; members are maintained via their own endpoints, not here.</summary>
public class FactionInput : IOrgInput
{
    public string Name { get; set; } = string.Empty;
    public string? Kind { get; set; }
    public string? Radio { get; set; }
    public string? Darkchat { get; set; }
    public string? IssuingTimes { get; set; }
    public string? Estate { get; set; }
    public string? RecognitionColor { get; set; }
    public string? Targets { get; set; }
    public string? Description { get; set; }
    public Classification Classification { get; set; } = Classification.Unknown;
    public string? ClassificationJustification { get; set; }
    public DocumentClassification? SecrecyLevel { get; set; }

    /// <summary>Why the secrecy level is loosened; required by the service when the audience widens.</summary>
    public string? SecrecyReason { get; set; }

    /// <summary>SAP list of the record; null leaves a stored list unchanged, an empty one is refused.</summary>
    public IReadOnlyList<string>? SapAgentIds { get; set; }

    /// <summary>State faction; never goes stale (recency stays "current").</summary>
    public bool IsStateFaction { get; set; }

    /// <summary>Criminal faction (Badfrak); ignored when <see cref="IsStateFaction"/> is set. New factions start as Badfrak, like the backfill.</summary>
    public bool IsBadFaction { get; set; } = true;

    public int? EstimatedMemberCount { get; set; }

    public List<RankInput> Ranks { get; set; } = new();
    public List<StockInput> WeaponStock { get; set; } = new();
    public List<StockInput> Inventory { get; set; } = new();

    /// <summary>Members captured at creation time; further maintained on the detail page.</summary>
    public List<MemberInput> Members { get; set; } = new();

    /// <summary>Form model of a stored record.</summary>
    public static FactionInput From(Faction f) => new()
    {
        Name = f.Name,
        Kind = f.Kind,
        Radio = f.Radio,
        Darkchat = f.Darkchat,
        IssuingTimes = f.IssuingTimes,
        Estate = f.Estate,
        RecognitionColor = f.RecognitionColor,
        Targets = f.Targets,
        Description = f.Description,
        Classification = f.Classification,
        SecrecyLevel = f.SecrecyLevel,
        IsStateFaction = f.IsStateFaction,
        IsBadFaction = f.IsBadFaction,
        EstimatedMemberCount = f.EstimatedMemberCount,
        Ranks = f.Ranks.OrderBy(r => r.Order).Select(r => new RankInput { Id = r.Id, Designation = r.Designation }).ToList(),
        WeaponStock = f.WeaponStock.Select(w => new StockInput { Designation = w.Designation, Quantity = w.Quantity }).ToList(),
        Inventory = f.Inventory.Select(l => new StockInput { Designation = l.Designation, Quantity = l.Quantity }).ToList(),
    };
}

public class RankInput
{
    /// <summary>Existing rank id; empty for new ranks. Drives rename detection on save.</summary>
    public string? Id { get; set; }
    public string Designation { get; set; } = string.Empty;
}

public class StockInput : IProfileMultiple
{
    public string Designation { get; set; } = string.Empty;
    public string? Quantity { get; set; }

    string IProfileMultiple.MainValue { get => Designation; set => Designation = value; }
    string? IProfileMultiple.Extra { get => Quantity; set => Quantity = value; }
}

/// <summary>Add/edit faction membership.</summary>
public class MemberInput
{
    public string PersonId { get; set; } = string.Empty;
    public string? Rank { get; set; }
    public bool IsLead { get; set; }
    public FactionMemberStatus Status { get; set; }

    /// <summary>Display only; ignored by service.</summary>
    public string? PersonName { get; set; }

    /// <summary>Auto-creates a new person if PersonId is empty.</summary>
    public string? NewPersonName { get; set; }

    /// <summary>Ends the person's memberships in other factions (only newly added members).</summary>
    public bool RemoveFromOtherFactions { get; set; }
}

/// <summary>Outcome counts of a bulk member reconcile, for the summary message.</summary>
public record BulkMemberResult(int Created, int AddedExisting, int AlreadyMembers, int Removed,
    int RemovedFromOtherFactions = 0);
