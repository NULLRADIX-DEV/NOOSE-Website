using NOOSE_Website.Models.Abstractions;
using System.ComponentModel.DataAnnotations.Schema;

namespace NOOSE_Website.Data.Entities.Operations;

/// <summary>A picture on an evidence protocol; the file lives outside wwwroot under a server-assigned name.</summary>
[Table("OperationBeweisbilder")]
public class OperationEvidencePhoto : IAuditable, ISoftDelete
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [Column("BeweisprotokollId")]
    public string ProtocolId { get; set; } = string.Empty;
    public OperationEvidenceProtocol? Protocol { get; set; }

    [Column("DateinameGespeichert")]
    public string FileNameSaved { get; set; } = string.Empty;

    public string OriginalName { get; set; } = string.Empty;

    public string ContentType { get; set; } = string.Empty;

    [Column("GroesseBytes")]
    public long SizeBytes { get; set; }

    /// <summary>When the items were read from the picture; null while unread.</summary>
    [Column("AusgelesenAm")]
    public DateTime? ReadAt { get; set; }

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
