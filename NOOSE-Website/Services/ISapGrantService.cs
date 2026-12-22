using System.Security.Claims;
using NOOSE_Website.Data;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>SAP list of a record: the agents who may open it besides the Board.</summary>
public interface ISapGrantService
{
    /// <summary>The list by codename, members who left marked; empty for a viewer who may not see the record.</summary>
    Task<IReadOnlyList<SapMemberView>> GetAsync(string entityType, string entityId, ClaimsPrincipal viewer,
        CancellationToken cancellationToken = default);

    /// <summary>Stages the list on the record's own save; null agentIds leave a stored list unchanged.</summary>
    /// <remarks>
    /// The caller has checked the old and the new level. A record that newly becomes SAP takes the actor along; an
    /// empty list for a record that stays SAP is refused; every other level drops the list.
    /// </remarks>
    Task SetInSaveAsync(AppDbContext db, string entityType, string entityId, DocumentClassification newLevel,
        IReadOnlyList<string>? agentIds, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Saves a changed list on its own; the record itself stays untouched.</summary>
    /// <remarks>Only the difference between the two lists is applied, so a change made meanwhile survives.</remarks>
    Task UpdateAsync(string entityType, string entityId, IReadOnlyList<string> before, IReadOnlyList<string> after,
        ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Stages the lists of two merged records: united on SAP, dropped on every other level.</summary>
    /// <remarks>Only a record stored as SAP brings its list; rows on any other are leftovers and are removed.</remarks>
    Task MergeInSaveAsync(AppDbContext db, string entityType, string sourceId, string targetId,
        DocumentClassification mergedLevel, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
}
