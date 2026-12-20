using NOOSE_Website.Models.Abstractions;
using NOOSE_Website.Models.Enums;
using System.ComponentModel.DataAnnotations.Schema;
using NOOSE_Website.Services;

namespace NOOSE_Website.Data.Entities.Common;

/// <summary>Reusable document in the central library; content stored as sanitized HTML, attached to records via generic sources.</summary>
[Table("Dokumente")]
public class Document : IAuditable, ISoftDelete, IClassifiableRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [Column("Titel")]
    public string Title { get; set; } = string.Empty;

    [Column("Kategorie")]
    public string? Category { get; set; }

    /// <summary>Server-side sanitized HTML content.</summary>
    [Column("InhaltHtml")]
    public string ContentHtml { get; set; } = string.Empty;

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

    /// <summary>Pinned to the top of the library; affects display order only.</summary>
    [Column("Angepinnt")]
    public bool Pinned { get; set; }

    /// <summary>When set, the document is taskforce-internal: visible only to that taskforce's members and leadership/admin, never to partners.</summary>
    [Column("BesitzerTaskforceId")]
    public string? OwnerTaskforceId { get; set; }

    /// <summary>The Google original 1:1, sanitized with the import profile; null for an ordinary document.</summary>
    /// <remarks>While set, view and print render it and the editor locks the text; ContentHtml carries the
    /// simplified copy that search, NOOSEI and links read.</remarks>
    [Column("ImportHtml")]
    public string? ImportedHtml { get; set; }

    [Column("ImportQuelle")]
    public ImportSourceKind? ImportSourceKind { get; set; }

    /// <summary>Google file id the import came from; null for an upload.</summary>
    [Column("ImportQuelleId")]
    public string? ImportSourceId { get; set; }

    [Column("ImportiertAm")]
    public DateTime? ImportedAt { get; set; }

    [Column("ImportiertVonId")]
    public string? ImportedById { get; set; }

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
