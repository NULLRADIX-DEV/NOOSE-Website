using NOOSE_Website.Models.Abstractions;
using System.ComponentModel.DataAnnotations.Schema;

namespace NOOSE_Website.Data.Entities.Operations;

/// <summary>One item and its quantity within an evidence protocol.</summary>
[Table("OperationBeweispositionen")]
public class OperationEvidenceLine : IAuditable, ISoftDelete
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [Column("BeweisprotokollId")]
    public string ProtocolId { get; set; } = string.Empty;
    public OperationEvidenceProtocol? Protocol { get; set; }

    /// <summary>Catalog item of the evidence room, when there is one. Loose link, no FK.</summary>
    [Column("AsservatId")]
    public string? ItemId { get; set; }

    [Column("Bezeichnung")]
    public string Name { get; set; } = string.Empty;

    [Column("Menge")]
    public int Quantity { get; set; }

    [Column("Reihenfolge")]
    public int Sort { get; set; }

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
