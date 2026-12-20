using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Models.Abstractions;
using NOOSE_Website.Models.Enums;
using System.ComponentModel.DataAnnotations.Schema;
using NOOSE_Website.Services;

namespace NOOSE_Website.Data.Entities.DrugRoutes;

/// <summary>A drug route as a full case file: stations, evidence photos, involved people and the faction running it.</summary>
[Table("Drogenrouten")]
public class DrugRoute : IAuditable, ISoftDelete, IClassifiableRecord, IArchivable
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>Human-readable unique case number (e.g. FIB-DR-2026-0001).</summary>
    [Column("Aktenzeichen")]
    public string CaseNumber { get; set; } = string.Empty;

    /// <summary>Route name; unique among active routes, compared via <see cref="Services.DrugRouteRules.Key"/>.</summary>
    [Column("Bezeichnung")]
    public string Designation { get; set; } = string.Empty;

    /// <summary>Substance moved along the route (free text).</summary>
    [Column("Substanz")]
    public string? Substance { get; set; }

    [Column("Beschreibung")]
    public string? Description { get; set; }

    [Column("Erkenntnisse")]
    public string? Findings { get; set; }

    [Column("Bemerkungen")]
    public string? Remarks { get; set; }

    /// <summary>Faction running the route; null while unknown.</summary>
    [Column("FraktionId")]
    public string? FactionId { get; set; }
    public Faction? Faction { get; set; }

    [Column("Einstufung")]
    public Classification Classification { get; set; } = Classification.Unknown;

    /// <summary>Legacy flag (any restriction), written only by <see cref="SecrecyLevel"/> for a rollback.</summary>
    [Obsolete("Read SecrecyLevel; legacy mirror only.")]
    [Column("IstVerschlusssache")]
    public bool IsClassified { get; set; }

    /// <summary>Legacy flag (RAP), written only by <see cref="SecrecyLevel"/> for a rollback.</summary>
    [Obsolete("Read SecrecyLevel; legacy mirror only.")]
    [Column("IstVerschlusssacheTRU")]
    public bool IsTRUClassified { get; set; }

    /// <summary>Legacy flag (AAP), written only by <see cref="SecrecyLevel"/> for a rollback.</summary>
    [Obsolete("Read SecrecyLevel; legacy mirror only.")]
    [Column("IstVerschlusssacheHRB")]
    public bool IsHRBClassified { get; set; }

    private DocumentClassification _secrecyLevel;

    /// <summary>Clearance level; setting it also writes the three legacy flags.</summary>
    [Column("Freigabe")]
    public DocumentClassification SecrecyLevel
    {
        get => _secrecyLevel;
        set
        {
            _secrecyLevel = value;
#pragma warning disable CS0618 // legacy mirror
            (IsClassified, IsTRUClassified, IsHRBClassified) = SecrecyMirror.ForRecord(value);
#pragma warning restore CS0618
        }
    }

    /// <summary>Any clearance level set (drives the lock indicator).</summary>
    [NotMapped]
    public bool IsRestricted => SecrecyLevel != DocumentClassification.None;

    [Column("VeralterungDeaktiviert")]
    public bool AgingDisabled { get; set; }

    public List<DrugRouteStation> Stations { get; set; } = new();
    public List<DrugRoutePerson> People { get; set; } = new();
    public List<DrugRoutePhoto> Photos { get; set; } = new();

    [Column("ErstelltAm")]
    public DateTime CreatedAt { get; set; }
    [Column("ErstelltVonId")]
    public string? CreatedById { get; set; }
    [Column("GeaendertAm")]
    public DateTime? ModifiedAt { get; set; }
    [Column("GeaendertVonId")]
    public string? ModifiedById { get; set; }

    [Column("IstGeloescht")]
    public bool IsDeleted { get; set; }
    [Column("GeloeschtAm")]
    public DateTime? DeletedAt { get; set; }
    [Column("GeloeschtVonId")]
    public string? DeletedById { get; set; }

    [Column("IstArchiviert")]
    public bool IsArchived { get; set; }
    [Column("ArchiviertAm")]
    public DateTime? ArchivedAt { get; set; }
    [Column("ArchiviertVonId")]
    public string? ArchivedById { get; set; }
    [Column("Archivgrund")]
    public string? ArchiveReason { get; set; }
}
