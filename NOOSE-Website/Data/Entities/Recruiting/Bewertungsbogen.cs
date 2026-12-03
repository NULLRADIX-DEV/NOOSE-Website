using NOOSE_Website.Models.Abstractions;
using System.ComponentModel.DataAnnotations.Schema;

namespace NOOSE_Website.Data.Entities.Recruiting;

/// <summary>One agent's interview rating of an application, a value per category.</summary>
[Table("Bewertungsboegen")]
public class Bewertungsbogen : IAuditable
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    public string BewerbungId { get; set; } = string.Empty;
    public Bewerbung? Bewerbung { get; set; }

    [Column("BewerterId")]
    public string RaterId { get; set; } = string.Empty;

    [Column("BewerterName")]
    public string RaterName { get; set; } = string.Empty;

    /// <summary>Category id to value 1-10; read through <c>ApplicationRatingService</c>.</summary>
    [Column("WerteJson")]
    public string ScoresJson { get; set; } = "{}";

    [Column("ErstelltAm")]
    public DateTime CreatedAt { get; set; }
    [Column("ErstelltVonId")]
    public string? CreatedById { get; set; }
    [Column("GeaendertAm")]
    public DateTime? ModifiedAt { get; set; }
    [Column("GeaendertVonId")]
    public string? ModifiedById { get; set; }
}
