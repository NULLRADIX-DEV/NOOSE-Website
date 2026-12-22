using NOOSE_Website.Authorization;

namespace NOOSE_Website.Services;

/// <summary>Everything the shared figures depend on; agents with the same one share a cache entry.</summary>
/// <remarks>The loads get only this, never the viewer behind it, so an entry cannot hold more than its key says.</remarks>
public readonly record struct DashboardAudience(bool LeadershipRead, ClearanceScope Clearance)
{
    /// <summary>The audience of a viewer; the agent id stays in only for someone on a SAP list.</summary>
    public static DashboardAudience From(ViewerScope scope, bool onSapList)
        => new(scope.MayClassifiedRead, scope.Clearance.Shared(onSapList));

    /// <summary>Cache-key part.</summary>
    public string Key => $"{(LeadershipRead ? "l" : "-")}|{Clearance.CacheKey}";

    /// <summary>A viewer with exactly these rights, for services that take a scope.</summary>
    public ViewerScope Viewer => new(MayClassifiedRead: LeadershipRead, MayAllTaskforces: LeadershipRead, Clearance.MeId,
        PartnerAgency: null, IsLeadership: LeadershipRead, IsInternalAgent: Clearance.IsInternal, Clearance: Clearance);
}
