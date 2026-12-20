using NOOSE_Website.Models.Abstractions;
using NOOSE_Website.Models.Enums;
using System.ComponentModel.DataAnnotations.Schema;
using NOOSE_Website.Services;

namespace NOOSE_Website.Data.Entities.Common;

/// <summary>An uploaded file in the central library; stored outside wwwroot, served only via a protected endpoint.</summary>
[Table("BibliothekDateien")]
public class LibraryFile : IAuditable, ISoftDelete, IClassifiableRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [Column("Titel")]
    public string Title { get; set; } = string.Empty;

    [Column("Kategorie")]
    public string? Category { get; set; }

    public string OriginalName { get; set; } = string.Empty;

    /// <summary>Server-assigned file name in the library folder (GUID + safe extension).</summary>
    [Column("DateinameGespeichert")]
    public string FileNameSaved { get; set; } = string.Empty;

    public string ContentType { get; set; } = string.Empty;

    [Column("GroesseBytes")]
    public long SizeBytes { get; set; }

    /// <summary>Legacy flag (EAP), written only by <see cref="SecrecyLevel"/> for a rollback.</summary>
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
            (IsClassified, IsTRUClassified, IsHRBClassified) = SecrecyMirror.ForDocument(value);
#pragma warning restore CS0618
        }
    }

    /// <summary>Old name of <see cref="SecrecyLevel"/>.</summary>
    [Obsolete("Use SecrecyLevel.")]
    [NotMapped]
    public DocumentClassification Classification
    {
        get => SecrecyLevel;
        set => SecrecyLevel = value;
    }

    /// <summary>Any clearance level set (drives the lock indicator).</summary>
    [NotMapped]
    public bool IsRestricted => SecrecyLevel != DocumentClassification.None;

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
}
