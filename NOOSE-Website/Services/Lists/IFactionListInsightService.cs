using NOOSE_Website.Models.Lists;

namespace NOOSE_Website.Services.Lists;

/// <summary>Counts and row details of the faction list, under the viewer's rights.</summary>
public interface IFactionListInsightService
{
    /// <summary>Row details by faction id; ids the viewer may not open are missing.</summary>
    Task<IReadOnlyDictionary<string, OrgRowExtras>> GetExtrasAsync(IReadOnlyList<string> ids, ViewerScope scope,
        CancellationToken cancellationToken = default);

    /// <summary>Rows behind each preset the viewer is offered, by preset key.</summary>
    Task<IReadOnlyDictionary<string, int>> GetPresetCountsAsync(ViewerScope scope, CancellationToken cancellationToken = default);
}
