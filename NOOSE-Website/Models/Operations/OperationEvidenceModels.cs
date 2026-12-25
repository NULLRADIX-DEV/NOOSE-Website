using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Evidence;

namespace NOOSE_Website.Models.Operations;

/// <summary>Form model for creating and editing an evidence protocol.</summary>
public sealed class EvidenceProtocolInput
{
    public EvidenceOrigin Origin { get; set; } = EvidenceOrigin.Vehicle;
    public string? LicensePlate { get; set; }
    public string? VehicleName { get; set; }

    /// <summary>Person file of the owner or holder; wins over a typed name.</summary>
    public string? PersonId { get; set; }

    /// <summary>Free name, only without a person file.</summary>
    public string? PersonName { get; set; }

    /// <summary>UTC time of the seizure.</summary>
    public DateTime SecuredAt { get; set; } = DateTime.UtcNow;
    public string? SecuredById { get; set; }
    public string? Notes { get; set; }
    public long Cash { get; set; }
    public long BlackMoney { get; set; }
    public List<EvidenceLineInput> Lines { get; set; } = new();

    /// <summary>State the changes were made on; null skips the check.</summary>
    public string? Version { get; set; }
}

/// <summary>A new protocol with the state it was stored in.</summary>
public sealed record SavedProtocol(string Id, string Version);

/// <summary>One evidence protocol as this viewer may read it.</summary>
/// <param name="PersonHidden">A person file is linked, but the viewer may not open it.</param>
/// <param name="EntryId">Live entry of the evidence room; its presence locks items and money.</param>
/// <param name="Version">Fingerprint of fields and items, sent back with an update.</param>
public sealed record EvidenceProtocolView(
    string Id,
    int Number,
    EvidenceOrigin Origin,
    string? LicensePlate,
    string? VehicleName,
    string? PersonId,
    string? PersonDisplay,
    string? PersonHref,
    bool PersonHidden,
    DateTime SecuredAt,
    string? SecuredBy,
    string? Notes,
    long Cash,
    long BlackMoney,
    IReadOnlyList<ScannedItem> Items,
    IReadOnlyList<EvidenceProtocolPhotoView> Photos,
    string? EntryId,
    string? EntryCaseNumber,
    bool MayEdit,
    bool MayDelete,
    string? SecuredById = null,
    string? Version = null);

/// <summary>A picture on a protocol, without its stored file name.</summary>
public sealed record EvidenceProtocolPhotoView(string Id, string OriginalName, bool WasRead)
{
    public string Url => UrlOf(Id);

    /// <summary>Address of a stored picture.</summary>
    public static string UrlOf(string id) => $"/dateien/operationen/beweis/{id}";
}

/// <summary>A person file that carries the searched plate.</summary>
public sealed record PlateHolder(string PersonId, string Name, string CaseNumber);
