using System.Security.Claims;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>Clearance level of a new record nobody chose a level for.</summary>
public static class DefaultClearance
{
    /// <summary>FAP, but Open when a release rule covers the new record or its author could not read FAP.</summary>
    public static async Task<DocumentClassification> ForNewAsync(AppDbContext db, string entityType, ClaimsPrincipal actor,
        bool isBadFaction = false, CancellationToken cancellationToken = default)
        => !ClearanceScope.From(actor).CanSee(DocumentClassification.Fap)
            || await PartnerVisibility.RulesCoverNewAsync(db, entityType, isBadFaction, cancellationToken)
                ? DocumentClassification.None
                : DocumentClassification.Fap;
}
