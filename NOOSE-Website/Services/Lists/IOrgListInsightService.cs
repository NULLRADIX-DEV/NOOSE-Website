using NOOSE_Website.Models.Lists;

namespace NOOSE_Website.Services.Lists;

/// <summary>Counts and row details of the faction, person group and party lists, under the viewer's rights.</summary>
/// <remarks>The record type is the class name of the entity.</remarks>
public interface IOrgListInsightService
{
    /// <summary>Row details by record id; ids the viewer may not open are missing.</summary>
    Task<IReadOnlyDictionary<string, OrgRowExtras>> GetExtrasAsync(string entityType, IReadOnlyList<string> ids,
        ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Rows behind each preset the viewer is offered, by preset key.</summary>
    Task<IReadOnlyDictionary<string, int>> GetPresetCountsAsync(string entityType, ViewerScope scope,
        CancellationToken cancellationToken = default);
}
