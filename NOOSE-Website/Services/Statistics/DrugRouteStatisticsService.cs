using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Data;
using NOOSE_Website.Models.Statistics;

namespace NOOSE_Website.Services.Statistics;

/// <inheritdoc cref="IDrugRouteStatisticsService" />
public class DrugRouteStatisticsService(
    IDbContextFactory<AppDbContext> dbFactory,
    IMemoryCache cache) : IDrugRouteStatisticsService
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(5);
    private const int TopN = 10;

    public async Task<DrugRouteComparison> GetAsync(StatisticsScope scope, CancellationToken cancellationToken = default)
    {
        if (scope.Viewer.IsPartner)
        {
            return DrugRouteComparison.Empty;
        }
        return await cache.GetOrCreateAsync($"stats:routes:v1:{scope.CacheToken}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheTtl;
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            var rows = await Query(db, scope.Viewer, scope.StartUtc(DateTime.UtcNow)).ToListAsync(cancellationToken);
            return rows.Count == 0 ? DrugRouteComparison.Empty : Compare(rows);
        }) ?? DrugRouteComparison.Empty;
    }

    public sealed record SightingRaw(string RouteId, string Designation, string? Substance, DateTime SeenAt, int PersonCount);

    /// <summary>Sightings of the readable, active routes since the given UTC time.</summary>
    public static IQueryable<SightingRaw> Query(AppDbContext db, ViewerScope viewer, DateTime sinceUtc)
        => from s in db.DrugRouteSightings.AsNoTracking()
           join r in db.DrugRoutes.OnlyActive().OnlyVisible(db, viewer) on s.DrugRouteId equals r.Id
           where s.SeenAt >= sinceUtc
           select new SightingRaw(r.Id, r.Designation, r.Substance, s.SeenAt, s.PersonCount);

    private static DrugRouteComparison Compare(List<SightingRaw> rows)
    {
        var points = rows.Select(r => new SightingPoint(r.SeenAt, r.PersonCount, r.RouteId, r.Designation)).ToList();
        var substances = rows.GroupBy(r => r.RouteId).ToDictionary(g => g.Key, g => g.First().Substance);
        var routes = DrugRouteActivityCalculator.Groups(points)
            .Select(g => new DrugRouteComparisonRow(g.Key!, g.Name, substances[g.Key!], g.Figures))
            .ToList();
        var top = routes.Take(TopN).ToList();
        return new DrugRouteComparison(DrugRouteActivityCalculator.Figures(points),
            new ChartGrid(top.Select(r => r.Designation).ToList(),
                [new ChartSeriesData("Personen je Sichtung", top.Select(r => Math.Round(r.Figures.Average, 1)).ToList())]),
            DrugRouteActivityCalculator.BusyHours(points), routes);
    }
}
