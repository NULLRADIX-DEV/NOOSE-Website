using System.Security.Claims;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Models.Evidence;
using NOOSE_Website.Models.Operations;

namespace NOOSE_Website.Services;

/// <summary>Evidence protocols of an operation; internal only, visibility inherits from the operation.</summary>
public interface IOperationEvidenceService
{
    /// <summary>Most pictures one protocol holds.</summary>
    const int MaxPhotos = 10;

    /// <summary>All protocols by number; empty for partners and for an operation the viewer cannot see.</summary>
    Task<List<EvidenceProtocolView>> GetAsync(string operationId, ViewerScope viewer, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Prefilled deposit for the evidence room; refuses whatever saving it would refuse.</summary>
    Task<EvidenceEntryInput> GetDepositDraftAsync(string protocolId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Adds a protocol with the operation's next number.</summary>
    Task<SavedProtocol> CreateAsync(string operationId, EvidenceProtocolInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Changes a protocol and returns its new version; refuses when someone else was faster.</summary>
    /// <remarks>Items and money are locked while it is in the evidence room.</remarks>
    Task<string> UpdateAsync(string id, EvidenceProtocolInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Soft-deletes a protocol; allowed for its creator or leadership.</summary>
    Task DeleteAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Deleted protocols of live operations the viewer may see.</summary>
    Task<List<OperationEvidenceProtocol>> GetTrashAsync(ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Restores a protocol with its items and pictures; leadership only.</summary>
    Task RestoreAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Stores a picture on a protocol and returns its id.</summary>
    Task<string> AddPhotoAsync(string protocolId, Stream content, string originalName, string contentType, long size,
        ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Soft-deletes a picture; the file stays.</summary>
    Task RemovePhotoAsync(string photoId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Marks pictures as read out; skips those the caller may not edit.</summary>
    Task MarkReadAsync(IReadOnlyCollection<string> photoIds, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>A picture for delivery, or null when the viewer may not see it.</summary>
    Task<OperationEvidencePhoto?> GetPhotoAsync(string photoId, ClaimsPrincipal viewer, CancellationToken cancellationToken = default);

    /// <summary>Person files with exactly this plate that the caller may open.</summary>
    Task<List<PlateHolder>> FindHoldersAsync(string plate, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
}
