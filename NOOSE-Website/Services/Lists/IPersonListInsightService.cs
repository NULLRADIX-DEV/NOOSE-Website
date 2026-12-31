using NOOSE_Website.Models.Lists;

namespace NOOSE_Website.Services.Lists;

/// <summary>Counts and row details of the people list, under the viewer's rights.</summary>
public interface IPersonListInsightService
{
    /// <summary>Row details by person id; ids the viewer may not open are missing.</summary>
    Task<IReadOnlyDictionary<string, PersonRowExtras>> GetExtrasAsync(IReadOnlyList<string> ids, ViewerScope scope,
        CancellationToken cancellationToken = default);

    /// <summary>Rows behind each preset the viewer is offered, by preset key.</summary>
    Task<IReadOnlyDictionary<string, int>> GetPresetCountsAsync(ViewerScope scope, CancellationToken cancellationToken = default);
}
