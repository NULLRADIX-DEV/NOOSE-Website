using System.Security.Claims;
using NOOSE_Website.Models.Timeline;

namespace NOOSE_Website.Services;

/// <summary>Unified chronological timeline of a record, merging audit and domain events. Read-only.</summary>
public interface ITimelineService
{
    /// <summary>All visible events of the record, newest first; empty if the viewer may not see it.</summary>
    Task<IReadOnlyList<TimelineEntry>> GetTimelineAsync(
        string entityType, string entityId, ClaimsPrincipal viewer,
        CancellationToken cancellationToken = default);

    /// <summary>The first <paramref name="count"/> events of <see cref="GetTimelineAsync"/>, without reading every source whole.</summary>
    Task<IReadOnlyList<TimelineEntry>> GetNewestAsync(
        string entityType, string entityId, ClaimsPrincipal viewer, int count,
        CancellationToken cancellationToken = default);

    /// <summary>Visible events by others since sinceUtc, newest first; no details or photos.</summary>
    Task<IReadOnlyList<TimelineEntry>> GetNewSinceAsync(
        string entityType, string entityId, ClaimsPrincipal viewer, DateTime sinceUtc,
        CancellationToken cancellationToken = default);

    /// <summary>Merged visible events of several records in one pass, newest first; records the viewer may not see contribute nothing.</summary>
    Task<IReadOnlyList<TimelineEntry>> GetTimelineForRecordsAsync(
        IReadOnlyList<(string Type, string Id)> records, ClaimsPrincipal viewer,
        CancellationToken cancellationToken = default);
}
