using NOOSE_Website.Models.Lists;

namespace NOOSE_Website.Services.Lists;

/// <summary>Counts and row details of the operation list, under the viewer's rights.</summary>
public interface IOperationListInsightService
{
    /// <summary>Row details by operation id; ids the viewer may not open are missing.</summary>
    Task<IReadOnlyDictionary<string, OperationRowExtras>> GetExtrasAsync(IReadOnlyList<string> ids, ViewerScope scope,
        CancellationToken cancellationToken = default);

    /// <summary>Rows behind each preset the viewer is offered, by preset key.</summary>
    Task<IReadOnlyDictionary<string, int>> GetPresetCountsAsync(ViewerScope scope, CancellationToken cancellationToken = default);
}
