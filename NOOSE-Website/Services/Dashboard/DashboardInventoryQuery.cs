using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Dashboard;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services.Dashboard;

/// <summary>Counts the records behind the tiles by their traits, with the filters of those tiles.</summary>
internal static class DashboardInventoryQuery
{
    // before grouping
    private sealed class Traits
    {
        public bool Done { get; init; }
        public Classification Classification { get; init; }
        public int? Score { get; init; }
        public bool Warned { get; init; }
        public bool Stale { get; init; }
        public bool Restricted { get; init; }
    }

    // latest reference per band
    private readonly record struct Cuts(bool Ages, DateTime Warned, DateTime Stale)
    {
        public static Cuts Of(RecencySettings settings, DateTime now)
            => new(!settings.AgingDisabled, now.AddDays(-settings.WarningDays), now.AddDays(-settings.StaleDays));
    }

    /// <summary>Every type but taskforces; one query each.</summary>
    /// <param name="split">Leadership rights; without them no cell knows about restrictions.</param>
    public static async Task<List<InventoryCell>> SharedAsync(AppDbContext db, ClearanceScope clearance, bool split,
        IReadOnlyDictionary<string, RecencySettings> settings, DateTime now, CancellationToken cancellationToken)
    {
        var cells = new List<InventoryCell>();

        var person = Cuts.Of(settings[nameof(Person)], now);
        cells.AddRange(await CountAsync(DashboardRecordType.Person, split, db.People.OnlyActive().OnlyVisible(db, clearance)
            .Select(p => new Traits
            {
                Done = false,
                Classification = p.Classification,
                Score = p.ThreatScore,
                Warned = person.Ages && !p.AgingDisabled && (p.ModifiedAt ?? p.CreatedAt) <= person.Warned,
                Stale = person.Ages && !p.AgingDisabled && (p.ModifiedAt ?? p.CreatedAt) <= person.Stale,
                Restricted = split && p.SecrecyLevel != DocumentClassification.None && p.SecrecyLevel != DocumentClassification.Fap,
            }), cancellationToken));

        cells.AddRange(await FactionsAsync(db, clearance, split, settings[nameof(Faction)], now, cancellationToken));

        var group = Cuts.Of(settings[nameof(PersonGroup)], now);
        cells.AddRange(await CountAsync(DashboardRecordType.PersonGroup, split, db.PersonGroups.OnlyActive().OnlyVisible(db, clearance)
            .Select(g => new Traits
            {
                Done = false,
                Classification = g.Classification,
                Score = 0,
                Warned = group.Ages && !g.AgingDisabled && (g.ModifiedAt ?? g.CreatedAt) <= group.Warned,
                Stale = group.Ages && !g.AgingDisabled && (g.ModifiedAt ?? g.CreatedAt) <= group.Stale,
                Restricted = split && g.SecrecyLevel != DocumentClassification.None && g.SecrecyLevel != DocumentClassification.Fap,
            }), cancellationToken));

        var party = Cuts.Of(settings[nameof(Party)], now);
        cells.AddRange(await CountAsync(DashboardRecordType.Party, split, db.Parties.OnlyActive().OnlyVisible(db, clearance)
            .Select(p => new Traits
            {
                Done = false,
                Classification = p.Classification,
                Score = 0,
                Warned = party.Ages && !p.AgingDisabled && (p.ModifiedAt ?? p.CreatedAt) <= party.Warned,
                Stale = party.Ages && !p.AgingDisabled && (p.ModifiedAt ?? p.CreatedAt) <= party.Stale,
                Restricted = split && p.SecrecyLevel != DocumentClassification.None && p.SecrecyLevel != DocumentClassification.Fap,
            }), cancellationToken));

        var route = Cuts.Of(settings[nameof(DrugRoute)], now);
        cells.AddRange(await CountAsync(DashboardRecordType.DrugRoute, split, db.DrugRoutes.OnlyActive().OnlyVisible(db, clearance)
            .Select(r => new Traits
            {
                Done = false,
                Classification = r.Classification,
                Score = 0,
                Warned = route.Ages && !r.AgingDisabled && (r.ModifiedAt ?? r.CreatedAt) <= route.Warned,
                Stale = route.Ages && !r.AgingDisabled && (r.ModifiedAt ?? r.CreatedAt) <= route.Stale,
                Restricted = split && r.SecrecyLevel != DocumentClassification.None && r.SecrecyLevel != DocumentClassification.Fap,
            }), cancellationToken));

        var operation = Cuts.Of(settings[nameof(Operation)], now);
        cells.AddRange(await CountAsync(DashboardRecordType.Operation, split, db.Operations.OnlyActive().OnlyVisible(db, clearance)
            .Select(o => new Traits
            {
                Done = false,
                Classification = o.Classification,
                Score = 0,
                Warned = operation.Ages && !o.AgingDisabled && (o.ModifiedAt ?? o.CreatedAt) <= operation.Warned,
                Stale = operation.Ages && !o.AgingDisabled && (o.ModifiedAt ?? o.CreatedAt) <= operation.Stale,
                Restricted = split && o.SecrecyLevel != DocumentClassification.None && o.SecrecyLevel != DocumentClassification.Fap,
            }), cancellationToken));

        var files = Cuts.Of(settings[nameof(Case)], now);
        cells.AddRange(await CountAsync(DashboardRecordType.Case, split, db.Cases.OnlyActive().OnlyVisible(db, clearance)
            .Select(v => new Traits
            {
                Done = v.Status == CaseStatus.Completed || v.Status == CaseStatus.Archived,
                Classification = v.Classification,
                Score = 0,
                Warned = files.Ages && !v.AgingDisabled && (v.ModifiedAt ?? v.CreatedAt) <= files.Warned,
                Stale = files.Ages && !v.AgingDisabled && (v.ModifiedAt ?? v.CreatedAt) <= files.Stale,
                Restricted = split && v.SecrecyLevel != DocumentClassification.None && v.SecrecyLevel != DocumentClassification.Fap,
            }), cancellationToken));

        return cells;
    }

    /// <summary>The viewer's own taskforces; they have no classification.</summary>
    public static async Task<List<InventoryCell>> TaskforcesAsync(AppDbContext db, ViewerScope scope,
        RecencySettings settings, DateTime now, CancellationToken cancellationToken)
    {
        var split = scope.MayClassifiedRead;
        var cuts = Cuts.Of(settings, now);
        var groups = await db.Taskforces.OnlyVisible(db, scope.MayAllTaskforces, scope.MeId).OnlyActive()
            .Select(t => new
            {
                Warned = cuts.Ages && !t.AgingDisabled && (t.ModifiedAt ?? t.CreatedAt) <= cuts.Warned,
                Stale = cuts.Ages && !t.AgingDisabled && (t.ModifiedAt ?? t.CreatedAt) <= cuts.Stale,
                Restricted = split && t.IsClassified,
            })
            .GroupBy(t => new { t.Warned, t.Stale, t.Restricted })
            .Select(g => new { g.Key.Warned, g.Key.Stale, g.Key.Restricted, Count = g.Count() })
            .ToListAsync(cancellationToken);

        return Merge(groups.Select(g => new InventoryCell(DashboardRecordType.Taskforce, false, null, null,
            Level(g.Warned, g.Stale), split ? g.Restricted : null, g.Count)));
    }

    private static async Task<List<InventoryCell>> CountAsync(DashboardRecordType type, bool split, IQueryable<Traits> records,
        CancellationToken cancellationToken)
    {
        var groups = await records
            .GroupBy(r => new { r.Done, r.Classification, r.Score, r.Warned, r.Stale, r.Restricted })
            .Select(g => new
            {
                g.Key.Done, g.Key.Classification, g.Key.Score, g.Key.Warned, g.Key.Stale, g.Key.Restricted,
                Count = g.Count(),
            })
            .ToListAsync(cancellationToken);

        // people only
        return Merge(groups.Select(g => new InventoryCell(type, g.Done, g.Classification,
            type == DashboardRecordType.Person ? HazardLevelLogic.From(g.Score) : null,
            Level(g.Warned, g.Stale), split ? g.Restricted : null, g.Count)));
    }

    // no SQL minimum
    private static async Task<List<InventoryCell>> FactionsAsync(AppDbContext db, ClearanceScope clearance, bool split,
        RecencySettings settings, DateTime now, CancellationToken cancellationToken)
    {
        var rows = await db.Factions.OnlyActive().OnlyVisible(db, clearance)
            .Select(f => new
            {
                f.Classification, f.SecrecyLevel, f.ThreatScore, f.IsStateFaction, f.AgingDisabled, f.CreatedAt,
                f.MembersRefreshedAt, f.StockRefreshedAt, f.ActivitiesRefreshedAt, f.DocsRefreshedAt,
            })
            .ToListAsync(cancellationToken);

        return Merge(rows.Select(f => new InventoryCell(DashboardRecordType.Faction, false, f.Classification,
            HazardLevelLogic.From(f.ThreatScore),
            RecencyAssessment.For(settings.AgingDisabled, f.AgingDisabled || f.IsStateFaction, false,
                settings.WarningDays, settings.StaleDays,
                FactionRecency.Reference(f.CreatedAt, f.MembersRefreshedAt, f.StockRefreshedAt,
                    f.ActivitiesRefreshedAt, f.DocsRefreshedAt), now),
            split ? f.SecrecyLevel is not (DocumentClassification.None or DocumentClassification.Fap) : null,
            1)));
    }

    // stale wins
    private static RecencyLevel Level(bool warned, bool stale)
        => stale ? RecencyLevel.Stale : warned ? RecencyLevel.Warning : RecencyLevel.Fresh;

    private static List<InventoryCell> Merge(IEnumerable<InventoryCell> cells)
        => cells.GroupBy(c => c with { Count = 0 })
            .Select(g => g.Key with { Count = g.Sum(c => c.Count) })
            .ToList();
}
