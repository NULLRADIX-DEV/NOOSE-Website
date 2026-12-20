using NOOSE_Website.Models.Abstractions;
using NOOSE_Website.Models.Enums;
using System.ComponentModel.DataAnnotations.Schema;
using NOOSE_Website.Services;

namespace NOOSE_Website.Data.Entities.Cases;

/// <summary>Umbrella case file bundling multiple records into one investigation via the generic link engine; assigned agents live in CaseAgent.</summary>
[Table("Vorgaenge")]
public class Case : IAuditable, ISoftDelete, IClassifiableRecord, IArchivable
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>Human-readable unique case number (e.g. FIB-V-2026-0001).</summary>
    [Column("Aktenzeichen")]
    public string CaseNumber { get; set; } = string.Empty;

    [Column("Titel")]
    public string Title { get; set; } = string.Empty;

    /// <summary>Case type/category, free text with suggestions.</summary>
    [Column("Typ")]
    public string? Type { get; set; }

    public CaseStatus Status { get; set; } = CaseStatus.Open;

    [Column("Beschreibung")]
    public string? Description { get; set; }

    [Column("Zusammenfassung")]
    public string? Summary { get; set; }

    [Column("Abschlussvermerk")]
    public string? ClosingNote { get; set; }

    /// <summary>Set once the status moves to completed/archived.</summary>
    [Column("AbgeschlossenAm")]
    public DateTime? CompletedAt { get; set; }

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

    /// <summary>Aging disabled: record never goes stale.</summary>
    [Column("VeralterungDeaktiviert")]
    public bool AgingDisabled { get; set; }

    public List<CaseAgent> Agents { get; set; } = new();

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
    /// <summary>Optional note shown on the banner and in the audit row.</summary>
    [Column("Archivgrund")]
    public string? ArchiveReason { get; set; }
}
