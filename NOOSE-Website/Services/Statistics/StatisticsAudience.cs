using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Data;
using NOOSE_Website.Models.Statistics;

namespace NOOSE_Website.Services.Statistics;

/// <summary>Lets agents of the same clearance share one cached chart.</summary>
internal static class StatisticsAudience
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(30);

    /// <summary>The scope reduced to its clearance, without the agent id unless the agent is on a SAP list.</summary>
    /// <remarks>Only for a chart that reads nothing but the clearance. One built on the hidden records also depends on
    /// taskforces, document exclusions and investigations of the agent, and keeps its own key.</remarks>
    public static async Task<StatisticsScope> SharedAsync(this StatisticsScope scope,
        IDbContextFactory<AppDbContext> dbFactory, IMemoryCache cache, CancellationToken cancellationToken = default)
    {
        var clearance = scope.Clearance;
        var listed = false;
        if (clearance is { SeesAll: false, IsInternal: true, MeId: { Length: > 0 } meId })
        {
            listed = await cache.GetOrCreateAsync($"stats:sap-listed:{meId}", async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = Lifetime;
                await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
                return await db.SapGrants.AnyAsync(g => g.AgentId == meId, cancellationToken);
            });
        }
        return scope with { Viewer = default(ViewerScope) with { Clearance = clearance.Shared(listed) } };
    }
}
