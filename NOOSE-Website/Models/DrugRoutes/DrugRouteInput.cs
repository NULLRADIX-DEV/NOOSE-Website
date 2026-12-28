using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Models.DrugRoutes;

/// <summary>Create/edit drug route record.</summary>
public class DrugRouteInput : IClearanceInput
{
    public string Designation { get; set; } = string.Empty;
    public string? Substance { get; set; }

    /// <summary>One category, or none yet.</summary>
    public string? CategoryId { get; set; }

    public string? Description { get; set; }
    public string? Findings { get; set; }
    public string? Remarks { get; set; }

    /// <summary>Faction running the route; null while unknown.</summary>
    public string? FactionId { get; set; }

    /// <summary>Display only; ignored by service.</summary>
    public string? FactionName { get; set; }

    public Classification Classification { get; set; } = Classification.Unknown;
    public string? ClassificationJustification { get; set; }
    public DocumentClassification? SecrecyLevel { get; set; }

    /// <summary>Why the secrecy level is loosened; required by the service when the audience widens.</summary>
    public string? SecrecyReason { get; set; }

    /// <summary>SAP list of the record; null leaves a stored list unchanged, an empty one is refused.</summary>
    public IReadOnlyList<string>? SapAgentIds { get; set; }

    /// <summary>Form model of a stored record.</summary>
    public static DrugRouteInput From(DrugRoute r) => new()
    {
        Designation = r.Designation,
        Substance = r.Substance,
        CategoryId = r.CategoryId,
        Description = r.Description,
        Findings = r.Findings,
        Remarks = r.Remarks,
        FactionId = r.FactionId,
        // keep hidden faction
        FactionName = r.Faction?.Name ?? (r.FactionId is null ? null : "Fraktion nicht einsehbar"),
        Classification = r.Classification,
        SecrecyLevel = r.SecrecyLevel,
    };
}

/// <summary>Add/edit one station.</summary>
public class DrugRouteStationInput
{
    public DrugRouteStationKind Kind { get; set; } = DrugRouteStationKind.Other;
    public string Location { get; set; } = string.Empty;
    public string? Description { get; set; }
}

/// <summary>Add/edit one sighting.</summary>
public class DrugRouteSightingInput
{
    /// <summary>Null means the whole route.</summary>
    public string? StationId { get; set; }

    /// <summary>UTC time of the sighting.</summary>
    public DateTime SeenAt { get; set; } = DateTime.UtcNow;
    public int PersonCount { get; set; }
    public string? Note { get; set; }
}

/// <summary>One sighting as the record shows it.</summary>
public sealed record DrugRouteSightingRow(string Id, DateTime SeenAt, int PersonCount, string? StationId, string Station,
    string? Note, string? AgentId, string? AgentName);

/// <summary>Add a person to a route.</summary>
public class DrugRoutePersonInput
{
    public string PersonId { get; set; } = string.Empty;
    public string? Role { get; set; }

    /// <summary>Display only; ignored by service.</summary>
    public string? PersonName { get; set; }

    /// <summary>Auto-creates new person if PersonId is empty.</summary>
    public string? NewPersonName { get; set; }
}

/// <summary>An active route already carries this designation; nothing was written.</summary>
/// <param name="ExistingId">The route holding the name; null when the actor may not see it.</param>
public sealed class DrugRouteDuplicateException(string designation, string? existingId, string? existingCaseNumber)
    : InvalidOperationException(existingCaseNumber is { } nr
        ? $"Die Route „{designation}“ ist bereits als {nr} erfasst."
        : $"Eine Route „{designation}“ ist bereits erfasst, die Akte ist für dich nicht einsehbar.")
{
    public string? ExistingId { get; } = existingId;
}
