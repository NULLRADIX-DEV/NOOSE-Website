using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Models.Statistics;
using NOOSE_Website.Services.Usage;

namespace NOOSE_Website.Services.Statistics;

/// <summary>Anonymous page load timings: how fast each page and section shows, per build.</summary>
/// <remarks>Admins only, like the usage section on /statistik.</remarks>
public interface ILoadTimeStatisticsService
{
    /// <summary>Timings of the range; <paramref name="build"/> null means all builds.</summary>
    Task<LoadTimeStatistics> GetAsync(ClaimsPrincipal actor, StatisticsScope scope, string? build, string? compareBuild,
        CancellationToken cancellationToken = default);
}

/// <inheritdoc cref="ILoadTimeStatisticsService" />
public sealed class LoadTimeStatisticsService(IDbContextFactory<AppDbContext> dbFactory) : ILoadTimeStatisticsService
{
    public async Task<LoadTimeStatistics> GetAsync(ClaimsPrincipal actor, StatisticsScope scope, string? build,
        string? compareBuild, CancellationToken cancellationToken = default)
    {
        Permission.RequireAdmin(actor);

        var now = DateTime.UtcNow;
        var to = UsageCollector.DayOf(now);
        var earliest = to.AddDays(-(LoadTimeRules.RetentionDays - 1));
        var from = DateOnly.FromDateTime(scope.StartUtc(MeetingTime.Local(now)));
        if (from < earliest)
        {
            from = earliest;
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var cells = await db.LoadTimeDays.AsNoTracking()
            .Where(r => r.Day >= from && r.Day <= to)
            .Select(r => new LoadTimeCell(r.Kind, r.Key, r.Build, r.Band, r.Day,
                r.Count, r.ReadyMsSum, r.FirstMsSum, r.QueriesSum, r.DbMsSum))
            .ToListAsync(cancellationToken);
        DateOnly? first = await db.LoadTimeDays.AsNoTracking().AnyAsync(cancellationToken)
            ? await db.LoadTimeDays.AsNoTracking().MinAsync(r => r.Day, cancellationToken)
            : null;

        return Summarize(from, to, first, cells, build, compareBuild);
    }

    /// <summary>Folds stored rows into the figures the page shows.</summary>
    public static LoadTimeStatistics Summarize(DateOnly from, DateOnly to, DateOnly? firstDay,
        IReadOnlyList<LoadTimeCell> cells, string? build, string? compareBuild)
    {
        var builds = cells
            .GroupBy(c => c.Build)
            .Select(g => new LoadTimeBuild(g.Key, g.Sum(c => c.Count), g.Min(c => c.Day), g.Max(c => c.Day)))
            .OrderByDescending(b => b.LastDay).ThenByDescending(b => VersionOf(b.Build))
            .ToList();

        var chosen = cells.Where(c => build is null || c.Build == build).ToList();
        var other = compareBuild is null ? null : cells.Where(c => c.Build == compareBuild).ToList();

        var rows = chosen.Select(c => (c.Kind, c.Key))
            .Concat(other?.Select(c => (c.Kind, c.Key)) ?? [])
            .Distinct()
            .Select(k => new LoadTimeRow(k.Kind, k.Key,
                Figures(chosen.Where(c => c.Kind == k.Kind && c.Key == k.Key)),
                other is null ? null : Figures(other.Where(c => c.Kind == k.Kind && c.Key == k.Key))))
            .OrderBy(r => r.Kind)
            .ThenByDescending(r => r.Figures.Count)
            .ThenBy(r => r.Key, StringComparer.Ordinal)
            .ToList();

        var totals = Enum.GetValues<LoadTimeKind>().ToDictionary(kind => kind, kind =>
            (Figures(chosen.Where(c => c.Kind == kind)),
             other is null ? (LoadTimeFigures?)null : Figures(other.Where(c => c.Kind == kind))));

        return new LoadTimeStatistics(from, to, firstDay, builds, totals, rows);
    }

    private static LoadTimeFigures Figures(IEnumerable<LoadTimeCell> cells)
    {
        var list = cells.ToList();
        var count = list.Sum(c => c.Count);
        if (count == 0)
        {
            return LoadTimeFigures.None;
        }
        var bands = list.GroupBy(c => c.Band).ToDictionary(g => g.Key, g => g.Sum(c => c.Count));
        return new LoadTimeFigures(
            count,
            LoadTimeRules.Percentile(bands, 0.5),
            LoadTimeRules.Percentile(bands, 0.9),
            (int)(list.Sum(c => c.FirstMs) / count),
            Math.Round((double)list.Sum(c => c.Queries) / count, 1),
            (int)(list.Sum(c => c.DbMs) / count));
    }

    private static Version VersionOf(string build) => Version.TryParse(build, out var v) ? v : new Version(0, 0);
}
