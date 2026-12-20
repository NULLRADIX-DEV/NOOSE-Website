using NOOSE_Website.Models.Abstractions;
using NOOSE_Website.Models.Enums;
using System.ComponentModel.DataAnnotations.Schema;

namespace NOOSE_Website.Data.Entities.Agents;

/// <summary>One agent holding AAP or RAP, optionally until a date; carried in the login claims.</summary>
[Table("AgentSicherheitsfreigaben")]
public class AgentClearanceGrant : IAuditable, ISoftDelete
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [Column("AgentId")]
    public string AgentId { get; set; } = string.Empty;

    [Column("Programm")]
    public ClearanceProgram Program { get; set; }

    /// <summary>Who granted it; null once that account is deleted, the row stays as history.</summary>
    [Column("ErteiltVonId")]
    public string? GrantedById { get; set; }

    [Column("ErteiltAm")]
    public DateTime GrantedAt { get; set; }

    /// <summary>Instant the grant ends, UTC; null = until revoked.</summary>
    [Column("GueltigBis")]
    public DateTime? ValidUntil { get; set; }

    [Column("Begruendung")]
    public string? Reason { get; set; }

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
