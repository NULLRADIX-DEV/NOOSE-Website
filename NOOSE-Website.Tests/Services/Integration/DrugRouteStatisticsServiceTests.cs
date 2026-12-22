using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Statistics;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Statistics;
using NOOSE_Website.Tests.Infrastructure;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Comparison of all routes by their sightings.</summary>
public sealed class DrugRouteStatisticsServiceTests
{
    private static DrugRouteStatisticsService Build(SqliteTestContext ctx)
        => new(ctx.Factory, new MemoryCache(new MemoryCacheOptions()));

    private static DrugRoute Route(string id, DocumentClassification level = DocumentClassification.None, bool archived = false)
        => new() { Id = id, CaseNumber = $"FIB-DR-2026-{id}", Designation = $"Route {id}", SecrecyLevel = level, IsArchived = archived };

    private static DrugRouteSighting Seen(string routeId, int count, int daysAgo = 1)
        => new() { DrugRouteId = routeId, PersonCount = count, SeenAt = DateTime.UtcNow.AddDays(-daysAgo) };

    private static void SeedRoutes(SqliteTestContext ctx)
    {
        using var db = ctx.NewContext();
        db.DrugRoutes.AddRange(Route("quiet"), Route("busy"), Route("secret", DocumentClassification.Leadership), Route("old", archived: true));
        db.DrugRouteSightings.AddRange(Seen("quiet", 1), Seen("quiet", 3), Seen("busy", 10), Seen("busy", 90, daysAgo: 60),
            Seen("secret", 20), Seen("old", 30));
        db.SaveChanges();
    }

    private static StatisticsScope Scope(ViewerScope viewer) => new(viewer, StatisticsRange.Days30);

    [Fact]
    public async Task Routes_are_ranked_by_average_within_the_window()
    {
        using var ctx = new SqliteTestContext();
        SeedRoutes(ctx);

        var result = await Build(ctx).GetAsync(Scope(TestScopes.Leader));

        Assert.Equal(["secret", "busy", "quiet"], result.Routes.Select(r => r.RouteId));
        Assert.Equal(10, result.Routes[1].Figures.Peak);
        Assert.Equal(2, result.Routes[2].Figures.Average);
        Assert.Equal(4, result.Total.Sightings);
        Assert.Equal(["Route secret", "Route busy", "Route quiet"], result.Busiest.Labels);
    }

    [Fact]
    public async Task A_classified_route_is_missing_for_a_field_agent()
    {
        using var ctx = new SqliteTestContext();
        SeedRoutes(ctx);

        var result = await Build(ctx).GetAsync(Scope(TestScopes.Junior));

        Assert.Equal(["busy", "quiet"], result.Routes.Select(r => r.RouteId));
        Assert.Equal(3, result.Total.Sightings);
        Assert.Equal(10, result.Total.Peak);
    }

    [Fact]
    public async Task A_partner_gets_nothing()
    {
        using var ctx = new SqliteTestContext();
        SeedRoutes(ctx);

        var result = await Build(ctx).GetAsync(Scope(TestScopes.Partner(PartnerAgency.Parlament)));

        Assert.Empty(result.Routes);
        Assert.Equal(0, result.Total.Sightings);
    }
}
