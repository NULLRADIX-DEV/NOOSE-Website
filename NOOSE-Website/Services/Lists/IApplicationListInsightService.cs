using NOOSE_Website.Models.Lists;

namespace NOOSE_Website.Services.Lists;

/// <summary>Counts and row details of the application list, under the viewer's rights.</summary>
public interface IApplicationListInsightService
{
    /// <summary>Row details by application id; empty for someone outside recruiting.</summary>
    Task<IReadOnlyDictionary<string, ApplicationRowExtras>> GetExtrasAsync(IReadOnlyList<string> ids, ViewerScope scope,
        CancellationToken cancellationToken = default);

    /// <summary>Rows behind each preset, by preset key.</summary>
    Task<IReadOnlyDictionary<string, int>> GetPresetCountsAsync(ViewerScope scope, CancellationToken cancellationToken = default);
}
