using NOOSE_Website.Models.Abstractions;
using System.ComponentModel.DataAnnotations.Schema;

namespace NOOSE_Website.Data.Entities.DrugRoutes;

/// <summary>How many people an agent saw on a route or at one of its stations.</summary>
[Table("DrogenroutenSichtungen")]
public class DrugRouteSighting : IAuditable, ISoftDelete
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [Column("DrogenrouteId")]
    public string DrugRouteId { get; set; } = string.Empty;
    public DrugRoute? DrugRoute { get; set; }

    /// <summary>Null means the whole route.</summary>
    [Column("StationId")]
    public string? StationId { get; set; }

    /// <summary>UTC time of the sighting.</summary>
    [Column("GesichtetAm")]
    public DateTime SeenAt { get; set; }

    [Column("Personenzahl")]
    public int PersonCount { get; set; }

    [Column("Notiz")]
    public string? Note { get; set; }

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
