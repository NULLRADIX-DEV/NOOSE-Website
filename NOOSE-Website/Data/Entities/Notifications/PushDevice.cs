using System.ComponentModel.DataAnnotations.Schema;

namespace NOOSE_Website.Data.Entities.Notifications;

/// <summary>One phone or browser that receives pushes for one account; never audited, searched or shown publicly.</summary>
[Table("PushAbos")]
public class PushDevice
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    public string AgentId { get; set; } = string.Empty;

    /// <summary>Address of the push service; a capability, so it is never logged.</summary>
    [Column("Endpunkt")]
    public string Endpoint { get; set; } = string.Empty;

    /// <summary>SHA-256 of the endpoint; one endpoint belongs to one account.</summary>
    [Column("EndpunktHash")]
    public string EndpointHash { get; set; } = string.Empty;

    public string P256dh { get; set; } = string.Empty;

    public string Auth { get; set; } = string.Empty;

    /// <summary>Short label from the user agent, display only.</summary>
    [Column("Geraet")]
    public string DeviceName { get; set; } = string.Empty;

    [Column("ErstelltAm")]
    public DateTime CreatedAt { get; set; }

    [Column("ZuletztZugestelltAm")]
    public DateTime? LastDeliveredAt { get; set; }
}
