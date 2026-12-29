using System.Security.Claims;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Timeline;

namespace NOOSE_Website.Services;

/// <summary>"Jetzt wichtig" of one record: what waits there, under the viewer's rights. Read-only.</summary>
public interface IRecordUrgencyService
{
    /// <summary>Due follow-ups, orders running out, news since the last visit, open requests; empty for unknown types and hidden records.</summary>
    Task<IReadOnlyList<UrgentView>> GetAsync(string entityType, string entityId, ClaimsPrincipal viewer,
        CancellationToken cancellationToken = default);

    /// <summary>The same, with the news the page has loaded already; null means there is none.</summary>
    /// <param name="since">When the viewer was here last, named beside the news.</param>
    Task<IReadOnlyList<UrgentView>> GetWithNewsAsync(string entityType, string entityId, ClaimsPrincipal viewer,
        IReadOnlyList<TimelineEntry>? news, DateTime? since = null, CancellationToken cancellationToken = default);
}
