using NOOSE_Website.Models.Abstractions;
using NOOSE_Website.Models.Enums;
using System.ComponentModel.DataAnnotations.Schema;

namespace NOOSE_Website.Data.Entities.Operations;

/// <summary>What was secured from one vehicle or person during an operation; visibility inherited from the operation.</summary>
[Table("OperationBeweisprotokolle")]
public class OperationEvidenceProtocol : IAuditable, ISoftDelete
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    public string OperationId { get; set; } = string.Empty;
    public Operation? Operation { get; set; }

    /// <summary>Running number inside the operation, never reused.</summary>
    [Column("Nummer")]
    public int Number { get; set; }

    [Column("Herkunft")]
    public EvidenceOrigin Origin { get; set; } = EvidenceOrigin.Vehicle;

    [Column("Kennzeichen")]
    public string? LicensePlate { get; set; }

    [Column("Fahrzeug")]
    public string? VehicleName { get; set; }

    /// <summary>Person file of the owner or holder. Loose link, no FK.</summary>
    public string? PersonId { get; set; }

    /// <summary>Name as written when no person file is linked.</summary>
    public string? PersonName { get; set; }

    /// <summary>UTC time of the seizure.</summary>
    [Column("GesichertAm")]
    public DateTime SecuredAt { get; set; }

    /// <summary>Agent who secured it. Loose link, no FK.</summary>
    [Column("GesichertVonId")]
    public string? SecuredById { get; set; }

    [Column("GesichertVonName")]
    public string? SecuredByName { get; set; }

    [Column("Notiz")]
    public string? Notes { get; set; }

    /// <summary>Documented only, never deposited.</summary>
    [Column("Bargeld")]
    public long Cash { get; set; }

    /// <summary>Documented only, never deposited.</summary>
    [Column("Schwarzgeld")]
    public long BlackMoney { get; set; }

    public List<OperationEvidenceLine> Lines { get; set; } = new();
    public List<OperationEvidencePhoto> Photos { get; set; } = new();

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
