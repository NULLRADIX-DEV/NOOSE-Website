using System.Security.Claims;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Models.Abductions;
using NOOSE_Website.Models.Common;

namespace NOOSE_Website.Services;

/// <summary>Everything the chips of a record header show, loaded together.</summary>
public sealed record RecordHeaderState(
    IReadOnlyList<Tag> Tags, bool Followed, IReadOnlyList<ShareChannel> Channels, IReadOnlyList<CompromisedRecord> Compromises)
{
    /// <summary>The state of a record the viewer may not see.</summary>
    public static RecordHeaderState Empty { get; } = new([], false, [], []);
}

/// <summary>Loads the header chips of a record in one parallel step.</summary>
public interface IRecordHeaderService
{
    /// <summary>Empty for an invisible or missing record; partners get no follow state and no channels.</summary>
    Task<RecordHeaderState> GetAsync(string entityType, string entityId, ClaimsPrincipal viewer, CancellationToken cancellationToken = default);

    /// <summary>Whether the viewer has any share channel; a viewer property, so the page can reserve the button slot with the head.</summary>
    Task<bool> HasShareChannelsAsync(ClaimsPrincipal viewer, CancellationToken cancellationToken = default);

    /// <summary>The viewer's follow state of a visible record, loaded with the head so the button is final from the first paint; false for partners.</summary>
    Task<bool> IsFollowedAsync(string entityType, string entityId, ClaimsPrincipal viewer, CancellationToken cancellationToken = default);
}
