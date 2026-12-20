using NOOSE_Website.Models.Abstractions;
using System.ComponentModel.DataAnnotations.Schema;

namespace NOOSE_Website.Data.Entities.Common;

/// <summary>One agent on the SAP list of a record; polymorphic like sources and comments.</summary>
[Table("SapFreigaben")]
public class SapGrant : IAuditable
{
    public long Id { get; set; }

    /// <summary>CLR name of the record type, via nameof.</summary>
    [Column("EntitaetTyp")]
    public string EntityType { get; set; } = string.Empty;

    [Column("EntitaetId")]
    public string EntityId { get; set; } = string.Empty;

    [Column("AgentId")]
    public string AgentId { get; set; } = string.Empty;

    /// <summary>Who put the agent on the list; null once that account is deleted, the row stays.</summary>
    [Column("ErteiltVonId")]
    public string? GrantedById { get; set; }

    [Column("ErteiltAm")]
    public DateTime GrantedAt { get; set; }

    [Column("ErstelltAm")]
    public DateTime CreatedAt { get; set; }
    [Column("ErstelltVonId")]
    public string? CreatedById { get; set; }
    [Column("GeaendertAm")]
    public DateTime? ModifiedAt { get; set; }
    [Column("GeaendertVonId")]
    public string? ModifiedById { get; set; }
}
